using System.Collections.Immutable;
using System.Text.Json;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Randomness;
using Xunit;

namespace Talgha.SlotEngine.Tests.Gambles;

public sealed class HigherCardGambleTests
{
    private static readonly HigherCardGamble Game = new(new GambleRules(5, 10_000));

    [Fact]
    public void EveryDistinctDealerPlayerPair_UsesRankOnlyAndHasSymmetricOutcomes()
    {
        var settings = System.Text.Json.Nodes.JsonNode.Parse(Fixtures.EngineFixtures.ReadSampleJson("GinAndSunriseGame.json"))!["gambleFeature"]!["settings"]!;
        var rules = new GambleRules(settings["maximumAttempts"]!.GetValue<int>(), settings["maximumPayoutUnits"]!.GetValue<long>());
        Assert.Equal("higher-card-v1", rules.Version);
        var classic = new HigherCardGamble(rules);
        int wins = 0;
        int ties = 0;
        int losses = 0;
        foreach (var dealer in Deck())
        {
            foreach (var player in Deck().Where(card => card != dealer))
            {
                var state = Awaiting(dealer, player) with { RulesKey = rules.ConfigurationKey };
                var result = classic.Pick(state, 0);
                classic.ValidateState(result);
                Assert.Equal(0, result.SelectedCardIndex);
                Assert.Equal(state.Cards, result.Cards);
                if (player.Rank > dealer.Rank)
                {
                    wins++;
                    Assert.Equal(GambleOutcome.Won, result.LastOutcome);
                    Assert.Equal(200, result.AmountUnits);
                    Assert.Equal(GambleStatus.Ready, result.Status);
                }
                else if (player.Rank == dealer.Rank)
                {
                    ties++;
                    Assert.Equal(GambleOutcome.Tied, result.LastOutcome);
                    Assert.Equal(100, result.AmountUnits);
                    Assert.Equal(GambleStatus.Ready, result.Status);
                }
                else
                {
                    losses++;
                    Assert.Equal(GambleOutcome.Lost, result.LastOutcome);
                    Assert.Equal(0, result.AmountUnits);
                    Assert.Equal(GambleStatus.Lost, result.Status);
                }
            }
        }

        Assert.Equal(1248, wins);
        Assert.Equal(156, ties);
        Assert.Equal(1248, losses);
        Assert.Equal(52 * 51, wins * 2 + ties);
    }

    [Fact]
    public void Deal_AllocatesFiveUniqueCardsAndPreventsRedealingBeforeResolution()
    {
        var recording = new RecordingDrawSource(new FixedDraws(0, 0, 0, 0, 0));
        var state = Game.Create("gamble-1", "spin-1", 100);

        var dealt = Game.Deal(state, recording);

        Assert.Equal(GambleStatus.Ready, state.Status);
        Assert.Empty(state.Cards);
        Assert.Equal(GambleStatus.AwaitingPick, dealt.Status);
        Assert.Equal(1, dealt.AttemptsUsed);
        Assert.Equal([52, 51, 50, 49, 48], recording.Snapshot().Select(draw => draw.Request.ExclusiveUpperBound));
        Assert.Equal(5, dealt.Cards.Distinct().Count());
        Assert.Equal(new PlayingCard(2, CardSuit.Clubs), dealt.Cards[0]);
        Assert.Equal(new PlayingCard(6, CardSuit.Clubs), dealt.Cards[4]);
        Assert.Throws<InvalidOperationException>(() => Game.Deal(dealt, new FixedDraws()));
        Assert.Throws<InvalidOperationException>(() => Game.Collect(dealt));
        Assert.Throws<ArgumentOutOfRangeException>(() => Game.Pick(dealt, 4));
    }

    [Fact]
    public void Collection_IsAvailableBeforeAnyDealAndBetweenAttempts()
    {
        var initial = Game.Create("collect", "spin", 100);
        var collected = Game.Collect(initial);
        Assert.Equal(GambleStatus.Collected, collected.Status);
        Assert.Equal(100, collected.AmountUnits);
        Game.ValidateState(collected);
        Assert.Throws<InvalidOperationException>(() => Game.Deal(collected, new FixedDraws()));
        Assert.Throws<InvalidOperationException>(() => Game.Collect(collected));

        var won = Game.Pick(Game.Deal(initial, new FixedDraws(0, 0, 0, 0, 0)), 0);
        var collectedWin = Game.Collect(won);
        Assert.Equal(GambleStatus.Collected, collectedWin.Status);
        Assert.Equal(200, collectedWin.AmountUnits);
        Game.ValidateState(collectedWin);
    }

    [Fact]
    public void MaximumAttempts_AutomaticallyCollectsWinsAndTies()
    {
        var game = new HigherCardGamble(new GambleRules(1, 10_000));
        foreach (var player in new[] { new PlayingCard(3, CardSuit.Clubs), new PlayingCard(2, CardSuit.Spades) })
        {
            var dealt = Awaiting(new PlayingCard(2, CardSuit.Clubs), player) with { RulesKey = game.Rules.ConfigurationKey };
            var result = game.Pick(dealt, 0);
            Assert.Equal(GambleStatus.Collected, result.Status);
            Assert.Equal(1, result.AttemptsUsed);
            Assert.Equal(player.Rank == 2 ? 100 : 200, result.AmountUnits);
            game.ValidateState(result);
            Assert.Throws<InvalidOperationException>(() => game.Deal(result, new FixedDraws()));
        }
    }

    [Fact]
    public void PayoutLimit_CollectsInFullInsteadOfClippingTheNextWin()
    {
        var game = new HigherCardGamble(new GambleRules(5, 300));
        var state = game.Deal(game.Create("limit", "spin", 100), new FixedDraws(0, 0, 0, 0, 0));

        var result = game.Pick(state, 0);

        Assert.Equal(200, result.AmountUnits);
        Assert.Equal(GambleStatus.Collected, result.Status);
        game.ValidateState(result);
        Assert.False(game.CanOffer(200));
        Assert.True(game.CanOffer(150));
        Assert.Throws<ArgumentOutOfRangeException>(() => game.Create("limit", "spin", 151));
    }

    [Fact]
    public void RestoredTie_CannotFollowAWinThatAlreadyTriggeredCollection()
    {
        var game = new HigherCardGamble(new GambleRules(2, 300));
        var tied = Awaiting(new PlayingCard(8, CardSuit.Clubs), new PlayingCard(8, CardSuit.Spades)) with
        {
            RulesKey = game.Rules.ConfigurationKey,
            AttemptsUsed = 2
        };
        var valid = game.Pick(tied, 0);
        Assert.Equal(GambleStatus.Collected, valid.Status);
        game.ValidateState(valid);

        // A previous win of 200 would already have collected under the 300-unit cap.
        Assert.Throws<ArgumentException>(() => game.ValidateState(valid with { AmountUnits = 200 }));
    }

    [Fact]
    public void MaximumIntegerAmount_DoublesWithoutOverflow()
    {
        var game = new HigherCardGamble(new GambleRules(5, long.MaxValue));
        long amount = long.MaxValue / 2;
        var state = game.Deal(game.Create("large", "spin", amount), new FixedDraws(0, 0, 0, 0, 0));

        var result = game.Pick(state, 0);

        Assert.Equal(long.MaxValue - 1, result.AmountUnits);
        Assert.Equal(GambleStatus.Collected, result.Status);
        game.ValidateState(result);
        Assert.False(game.CanOffer(long.MaxValue));
    }

    [Fact]
    public void MultipleAttempts_RecordUniqueDrawIdentitiesAndReplayAfterStateSerialization()
    {
        var initial = Game.Create("replay", "spin", 100);
        var recording = new RecordingDrawSource(new FixedDraws(0, 0, 0, 0, 0, 2, 0, 0, 0, 0));
        var first = Game.Deal(initial, recording);
        var ready = Game.Pick(first, 0);
        var restored = JsonSerializer.Deserialize<GambleState>(JsonSerializer.Serialize(ready))!;
        var second = Game.Deal(restored, recording);
        var final = Game.Pick(second, 2);

        var replay = new ReplayDrawSource(recording.Snapshot());
        var replayFirst = Game.Deal(initial, replay);
        var replaySecond = Game.Deal(Game.Pick(replayFirst, 0), replay);
        var replayFinal = Game.Pick(replaySecond, 2);

        Assert.Equal(JsonSerializer.Serialize(final), JsonSerializer.Serialize(replayFinal));
        Assert.Equal(400, final.AmountUnits); // The chosen five beats the dealer's four. The first choice loses.
        Assert.Equal(2, final.AttemptsUsed);
        Assert.Equal(Enumerable.Range(0, 10).Select(index => (long)index), recording.Snapshot().Select(draw => draw.Request.Ordinal));
        Assert.Equal(new DrawRequest("gamble/replay", 5, "higher-card-v1/attempt/2/card/0", 52), recording.Snapshot()[5].Request);
        Assert.Throws<InvalidOperationException>(() => Game.Deal(initial with { GambleId = "another" }, replay));
        Assert.Throws<InvalidOperationException>(() => Game.Deal(initial, new ReplayDrawSource([])));
    }

    [Fact]
    public void InvalidRulesAndOffers_AreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GambleRules(0, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GambleRules(1, 1));
        foreach (long amount in new long[] { -1, 0, 5001, long.MaxValue })
        {
            Assert.False(Game.CanOffer(amount));
            Assert.Throws<ArgumentOutOfRangeException>(() => Game.Create("gamble", "spin", amount));
        }
    }

    [Fact]
    public void RestoredDealIsValidatedBeforeSelectionAndAmountProgression()
    {
        var state = Game.Deal(Game.Create("validation", "spin", 100), new FixedDraws(0, 0, 0, 0, 0));
        var malformed = state with
        {
            Cards = [],
            Status = GambleStatus.Ready,
            SelectedCardIndex = 3,
            AmountUnits = 101
        };

        var error = Assert.Throws<ArgumentException>("state", () => Game.ValidateState(malformed));

        Assert.StartsWith("A deal must contain five distinct standard playing cards.", error.Message);
    }

    [Fact]
    public void InvalidRestoredStates_AreRejected()
    {
        var state = Game.Deal(Game.Create("validation", "spin", 100), new FixedDraws(0, 0, 0, 0, 0));
        GambleState[] invalid =
        [
            state with { RulesKey = "old-rules" },
            state with { AttemptsUsed = 6 },
            state with { AmountUnits = 101 },
            state with { AmountUnits = 200 },
            state with { Cards = state.Cards.SetItem(1, state.Cards[0]) },
            state with { Cards = state.Cards.SetItem(1, new PlayingCard(15, CardSuit.Clubs)) },
            state with { LastOutcome = GambleOutcome.Won },
            state with { Status = GambleStatus.Collected },
            state with { AttemptsUsed = 0 }
        ];
        foreach (var malformed in invalid)
        {
            Assert.Throws<ArgumentException>(() => Game.ValidateState(malformed));
        }

        var won = Game.Pick(state, 0);
        Assert.Throws<ArgumentException>(() => Game.ValidateState(won with { LastOutcome = GambleOutcome.Tied }));
        Assert.Throws<ArgumentException>(() => Game.ValidateState(won with { AmountUnits = 100 }));
        Assert.Throws<ArgumentException>(() => Game.ValidateState(won with { AttemptsUsed = 5 }));
        Assert.Throws<ArgumentException>(() => Game.ValidateState(won with { Status = GambleStatus.Lost }));
    }

    private static GambleState Awaiting(PlayingCard dealer, PlayingCard player) =>
        Game.Create("comparison", "spin", 100) with
        {
            AttemptsUsed = 1,
            Status = GambleStatus.AwaitingPick,
            Cards = new[] { dealer, player }.Concat(Deck().Where(card => card != dealer && card != player).Take(3)).ToImmutableArray()
        };

    private static IEnumerable<PlayingCard> Deck() =>
        Enumerable.Range(0, 52).Select(index => new PlayingCard(index % 13 + 2, (CardSuit)(index / 13)));

    private sealed class FixedDraws(params int[] values) : IRandomDrawSource
    {
        private int _used;
        public int Next(DrawRequest request) => values[_used++];
    }
}
