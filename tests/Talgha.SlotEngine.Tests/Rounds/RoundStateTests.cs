using Talgha.SlotEngine.Gambles.Modules;
using System.Text.Json;
using System.Text.Json.Nodes;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Limits;
using Talgha.SlotEngine.Rounds;
using Talgha.SlotEngine.Spins;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Rounds;

public sealed class RoundStateTests
{
    private readonly ISlotEngine _engine = new SlotEngine();

    [Theory]
    [InlineData("{\"kind\":\"deal\"}")]
    [InlineData("{\"kind\":\"pick\",\"CardIndex\":0}")]
    [InlineData("{\"kind\":\"collect\"}")]
    public void RemovedCardActionEnvelopes_AreRejected(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<RoundAction>(json));

    [Fact]
    public void RemovedGambleSnapshotField_IsRejected()
    {
        var game = RoundFixtures.Game();
        var state = RoundFixtures.Start(_engine, game).State;
        var json = JsonNode.Parse(RoundStateSerializer.Serialize(game, state))!;
        json["Gamble"] = null;

        Assert.Throws<JsonException>(() => RoundStateSerializer.Deserialize(game, json.ToJsonString()));
    }

    [Fact]
    public void RestoredDeal_PreservesHiddenCardsAndCanContinueWithNoNewRandomness()
    {
        var game = RoundFixtures.Game(maximumAttempts: 1);
        var start = RoundFixtures.Start(_engine, game);
        var deal = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), new Tape(0, 0, 0, 0, 0));

        string json = RoundStateSerializer.Serialize(game, deal.State);
        var restored = RoundStateSerializer.Deserialize(game, json);
        var result = _engine.Apply(game, restored, RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), new Tape());

        Assert.Equal(RoundFixtures.Hand(deal.State).Cards, RoundFixtures.Hand(restored).Cards);
        Assert.Equal(json, RoundStateSerializer.Serialize(game, restored));
        Assert.Equal(400, result.State.FinalPayoutUnits);
        Assert.Empty(result.Draws);
        Assert.Equal(RoundPhase.GambleActive, _engine.Present(game, restored).Phase);
    }

    [Fact]
    public void RestoredState_MustBindRoundSpinGambleAndCurrentRelease()
    {
        var game = RoundFixtures.Game();
        var state = RoundFixtures.Start(_engine, game).State;
        RoundState[] invalid =
        [
            state with { RoundId = "another-round" },
            state with { RoundId = "invalid-\uD800" },
            state with { RulesKey = "unknown-round-v1" },
            state with { Revision = 0 },
            state with { Revision = 100 },
            state with { Feature = null },
            state with { Spin = state.Spin with { GameFingerprint = "another-game" } },
            state with { Spin = state.Spin with { GameId = "another-game" } },
            state with { Spin = state.Spin with { MathVersion = "another-version" } },
            state with { Spin = state.Spin with { EngineVersion = "another-build" } },
            state with { Spin = state.Spin with { EngineBuildId = Guid.Empty } },
            RoundFixtures.WithHand(state, RoundFixtures.Hand(state) with { GambleId = "unrelated" }),
            RoundFixtures.WithHand(state, RoundFixtures.Hand(state) with { SpinEvaluationId = "unrelated" }),
            RoundFixtures.WithHand(state, RoundFixtures.Hand(state) with { InitialAmountUnits = 100, AmountUnits = 100 })
        ];

        foreach (var malformed in invalid)
        {
            Assert.ThrowsAny<ArgumentException>(() => _engine.ValidateState(game, malformed));
            Assert.ThrowsAny<ArgumentException>(() => _engine.Present(game, malformed));
            Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, malformed, RoundAction.PlayGamble.From(new HigherCardAction("deal")), new Tape()));
        }

        var changedGame = RoundFixtures.Game(maximumAttempts: 4);
        Assert.ThrowsAny<ArgumentException>(() => _engine.ValidateState(changedGame, state));
    }

    [Fact]
    public void RestoredState_RejectsCardsOrStatusInconsistentWithProgress()
    {
        var game = RoundFixtures.Game();
        var start = RoundFixtures.Start(_engine, game);
        var deal = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), new Tape(0, 0, 0, 0, 0));
        var cards = RoundFixtures.Hand(deal.State).Cards;
        RoundState[] invalid =
        [
            deal.State with { Revision = 3 },
            RoundFixtures.WithHand(deal.State, RoundFixtures.Hand(deal.State) with { Cards = cards.SetItem(1, cards[0]) }),
            RoundFixtures.WithHand(deal.State, RoundFixtures.Hand(deal.State) with { SelectedCardIndex = 0 }),
            RoundFixtures.WithHand(deal.State, RoundFixtures.Hand(deal.State) with { AmountUnits = 400 }),
            RoundFixtures.WithHand(deal.State, RoundFixtures.Hand(deal.State) with { Status = GambleStatus.Collected })
        ];

        foreach (var malformed in invalid)
        {
            Assert.ThrowsAny<ArgumentException>(() => _engine.ValidateState(game, malformed));
        }
    }

    [Fact]
    public void StrictArchive_RejectsUnknownMissingDuplicateAndMalformedFields()
    {
        var game = RoundFixtures.Game();
        var state = RoundFixtures.Start(_engine, game).State;
        string json = RoundStateSerializer.Serialize(game, state);
        var unknown = JsonNode.Parse(json)!;
        unknown["Unknown"] = true;
        var missing = JsonNode.Parse(json)!.AsObject();
        Assert.True(missing.Remove("RoundId"));
        string duplicate = json.Insert(json.IndexOf('{') + 1, "\"RoundId\":\"duplicate\",");
        var invalid = JsonNode.Parse(json)!;
        invalid["Revision"] = -1;

        Assert.Throws<JsonException>(() => RoundStateSerializer.Deserialize(game, unknown.ToJsonString()));
        Assert.Throws<JsonException>(() => RoundStateSerializer.Deserialize(game, missing.ToJsonString()));
        Assert.Throws<JsonException>(() => RoundStateSerializer.Deserialize(game, duplicate));
        Assert.Throws<JsonException>(() => RoundStateSerializer.Deserialize(game, invalid.ToJsonString()));
        Assert.Throws<JsonException>(() => RoundStateSerializer.Deserialize(game, "null"));
    }

    [Fact]
    public void RestoredState_RejectsMissingConfiguredSpinCapEvenWhenAwardAccountingReconciles()
    {
        var game = new GameDefinitionBuilder(RoundFixtures.Game(gamble: false))
        {
            Policies = new GamePolicies { WinLimit = new TotalStakeWinLimit(1) }
        }.Build();
        var state = RoundFixtures.Start(_engine, game).State;
        Assert.Equal(200, state.Spin.RawPayoutUnits);
        Assert.Equal(100, state.FinalPayoutUnits);
        var uncapped = state with
        {
            Spin = state.Spin with { TotalPayoutUnits = 200, CapAdjustmentUnits = 0 }
        };

        // The archive is internally consistent; only the configured game reveals the missing cap.
        Assert.NotEmpty(SpinResultSerializer.Serialize(uncapped.Spin));
        Assert.ThrowsAny<ArgumentException>(() => _engine.ValidateState(game, uncapped));
        Assert.Throws<JsonException>(() => RoundStateSerializer.Deserialize(game, JsonSerializer.Serialize(uncapped)));
    }

    [Fact]
    public void RestoredState_RejectsSelfConsistentAwardsExceedingConfiguredPayoutBounds()
    {
        var game = RoundFixtures.Game(gamble: false);
        var state = RoundFixtures.Start(_engine, game).State;
        var originalAward = Assert.Single(state.Spin.LineAwards);
        var inflated = state with
        {
            Spin = state.Spin with
            {
                LineAwards = [originalAward with { PaytableMultiplier = 10, BasePayoutUnits = 1000 }],
                RawPayoutUnits = 1000,
                TotalPayoutUnits = 1000
            }
        };

        // Itemized and total payouts agree but exceed this game's maximum ordinary award of 200.
        Assert.NotEmpty(SpinResultSerializer.Serialize(inflated.Spin));
        Assert.ThrowsAny<ArgumentException>(() => _engine.ValidateState(game, inflated));
        Assert.Throws<JsonException>(() => RoundStateSerializer.Deserialize(game, JsonSerializer.Serialize(inflated)));
    }
}
