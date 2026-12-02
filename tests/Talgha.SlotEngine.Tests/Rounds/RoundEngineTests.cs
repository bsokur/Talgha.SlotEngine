using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Limits;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Rounds;

public sealed class RoundEngineTests
{
    private readonly ISlotEngine _engine = new SlotEngine();

    [Fact]
    public void CompleteRound_OffersGambleProcessesChoiceAndReturnsFinalEntitlement()
    {
        var game = RoundFixtures.Game();
        var spinDraws = new Tape(0, 0, 0);
        var start = _engine.Apply(game, null, new RoundAction.Start("round-1", 100), spinDraws);

        Assert.Equal(200, start.State.Spin.TotalPayoutUnits);
        Assert.Equal(200, start.State.PendingPayoutUnits);
        Assert.Null(start.State.FinalPayoutUnits);
        Assert.Equal(RoundPhase.GambleActive, start.State.Phase);
        Assert.Equal(1, start.State.Revision);
        Assert.Equal(3, spinDraws.Used);
        Assert.Equal([RoundActionKind.PlayGamble], start.View.AllowedActions);
        Assert.Equal(["deal", "collect"], start.View.Feature!.AllowedActions);

        var cardDraws = new Tape(0, 0, 0, 0, 0);
        var deal = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), cardDraws);
        Assert.Equal(RoundPhase.GambleActive, deal.State.Phase);
        Assert.Equal(2, deal.State.Revision);
        Assert.Equal(5, cardDraws.Used);
        Assert.Equal([RoundActionKind.PlayGamble], deal.View.AllowedActions);
        Assert.Equal(["pick"], deal.View.Feature!.AllowedActions);

        var noDraws = new Tape();
        var pick = _engine.Apply(game, deal.State, RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), noDraws);
        Assert.Equal(GambleOutcome.Won, RoundFixtures.Hand(pick.State).LastOutcome);
        Assert.Equal(400, pick.State.PendingPayoutUnits);
        Assert.Equal(RoundPhase.GambleActive, pick.State.Phase);
        Assert.Equal(3, pick.State.Revision);
        Assert.Equal(0, noDraws.Used);

        var collect = _engine.Apply(game, pick.State, RoundAction.PlayGamble.From(new HigherCardAction("collect")), noDraws);
        Assert.Equal(RoundPhase.Completed, collect.State.Phase);
        Assert.Equal(0, collect.State.PendingPayoutUnits);
        Assert.Equal(400, collect.State.FinalPayoutUnits);
        Assert.Equal(400, collect.View.FinalPayoutUnits);
        Assert.Equal(4, collect.State.Revision);
        Assert.Empty(collect.View.AllowedActions);
        Assert.Equal(0, noDraws.Used);

        // Previous snapshots remain unchanged as the round progresses.
        Assert.Equal(GambleStatus.Ready, RoundFixtures.Hand(start.State).Status);
        Assert.Empty(RoundFixtures.Hand(start.State).Cards);
        Assert.Equal(GambleStatus.AwaitingPick, RoundFixtures.Hand(deal.State).Status);
        Assert.Null(RoundFixtures.Hand(deal.State).SelectedCardIndex);
    }

    [Theory]
    [InlineData(false, 10_000, 0, 200)]
    [InlineData(true, 300, 0, 200)]
    [InlineData(true, 10_000, 1, 0)]
    public void DisabledIneligibleOrLosingSpin_CompletesWithoutGamble(bool enabled, long limit, int stop, long payout)
    {
        var game = RoundFixtures.Game(maximumPayoutUnits: limit, gamble: enabled);

        var result = _engine.Apply(game, null, new RoundAction.Start("direct", 100), new Tape(stop, stop, stop));

        Assert.Equal(RoundPhase.Completed, result.State.Phase);
        Assert.Equal(payout, result.State.FinalPayoutUnits);
        Assert.Equal(0, result.State.PendingPayoutUnits);
        Assert.Null(result.State.Feature);
        Assert.Null(result.View.Feature);
        Assert.Empty(result.View.AllowedActions);
        _engine.ValidateState(game, result.State);
    }

    [Fact]
    public void CollectionBeforeDealing_CompletesWithoutDrawingCards()
    {
        var game = RoundFixtures.Game();
        var start = RoundFixtures.Start(_engine, game);
        var source = new Tape();

        var result = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new HigherCardAction("collect")), source);

        Assert.Equal(200, result.State.FinalPayoutUnits);
        Assert.Equal(GambleStatus.Collected, RoundFixtures.Hand(result.State).Status);
        Assert.Empty(RoundFixtures.Hand(result.State).Cards);
        Assert.Equal(0, source.Used);
    }

    [Fact]
    public void CommittedDeal_OnlyAllowsOneValidPick()
    {
        var game = RoundFixtures.Game();
        var start = RoundFixtures.Start(_engine, game);
        var deal = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), new Tape(0, 0, 0, 0, 0));
        var source = new Tape();

        Assert.Throws<InvalidOperationException>(() => _engine.Apply(game, deal.State, RoundAction.PlayGamble.From(new HigherCardAction("collect")), source));
        Assert.Throws<InvalidOperationException>(() => _engine.Apply(game, deal.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), source));
        Assert.Throws<InvalidOperationException>(() => _engine.Apply(game, deal.State, new RoundAction.Start("other", 100), source));
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, deal.State, RoundAction.PlayGamble.From(new HigherCardAction("pick", -1)), source));
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, deal.State, RoundAction.PlayGamble.From(new HigherCardAction("pick", 4)), source));
        Assert.Equal(0, source.Used);

        var picked = _engine.Apply(game, deal.State, RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), source);
        Assert.Throws<InvalidOperationException>(() => _engine.Apply(game, picked.State, RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), source));
    }

    [Theory]
    [InlineData(0, 0, GambleOutcome.Won, 400)]
    [InlineData(0, 12, GambleOutcome.Tied, 200)]
    [InlineData(12, 0, GambleOutcome.Lost, 0)]
    public void FinalAttempt_CompletesWithCalculatedPayout(int dealerDraw, int playerDraw, GambleOutcome outcome, long payout)
    {
        var game = RoundFixtures.Game(maximumAttempts: 1);
        var start = RoundFixtures.Start(_engine, game);
        var deal = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), new Tape(dealerDraw, playerDraw, 0, 0, 0));

        var result = _engine.Apply(game, deal.State, RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), new Tape());

        Assert.Equal(outcome, RoundFixtures.Hand(result.State).LastOutcome);
        Assert.Equal(RoundPhase.Completed, result.State.Phase);
        Assert.Equal(payout, result.State.FinalPayoutUnits);
        Assert.Equal(3, result.State.Revision);
        Assert.Empty(result.View.AllowedActions);
        _engine.ValidateState(game, result.State);
    }

    [Fact]
    public void PayoutLimit_AutomaticallyCollectsTheWholeWin()
    {
        var game = RoundFixtures.Game(maximumPayoutUnits: 600);
        var start = RoundFixtures.Start(_engine, game);
        var deal = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), new Tape(0, 0, 0, 0, 0));

        var result = _engine.Apply(game, deal.State, RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), new Tape());

        Assert.Equal(RoundPhase.Completed, result.State.Phase);
        Assert.Equal(400, result.State.FinalPayoutUnits);
        Assert.Equal(1, RoundFixtures.Hand(result.State).AttemptsUsed);
    }

    [Fact]
    public void CompletedRound_RejectsAllFurtherActions()
    {
        var game = RoundFixtures.Game();
        var start = RoundFixtures.Start(_engine, game);
        var complete = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new HigherCardAction("collect")), new Tape());
        RoundAction[] actions = [RoundAction.PlayGamble.From(new HigherCardAction("deal")), RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), RoundAction.PlayGamble.From(new HigherCardAction("collect")), new RoundAction.Start("new", 100)];
        foreach (var action in actions)
        {
            Assert.Throws<InvalidOperationException>(() => _engine.Apply(game, complete.State, action, new Tape()));
        }
    }

    [Fact]
    public void StartRequiresOptInValidStakeAndIdentityBeforeDrawing()
    {
        var game = RoundFixtures.Game();
        var standalone = new GameDefinitionBuilder(game) { RoundRules = null, GambleFeature = null }.Build();
        var source = new Tape();

        Assert.Throws<InvalidOperationException>(() => _engine.Apply(standalone, null, new RoundAction.Start("standalone", 100), source));
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, null, new RoundAction.Start(" ", 100), source));
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, null, new RoundAction.Start("round-\uD800", 100), source));
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, null, new RoundAction.Start("bad-stake", 99), source));
        Assert.Throws<ArgumentNullException>(() => _engine.Apply(game, null, RoundAction.PlayGamble.From(new HigherCardAction("deal")), source));
        Assert.Equal(0, source.Used);
    }

    [Fact]
    public void PublicView_RevealsDealerBeforePickAndChoicesOnlyAfterPick()
    {
        var game = RoundFixtures.Game();
        var start = RoundFixtures.Start(_engine, game);
        Assert.Null(RoundFixtures.CardView(start.View).Dealer);
        Assert.Empty(RoundFixtures.CardView(start.View).RevealedChoices);

        var deal = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), new Tape(0, 0, 0, 0, 0));
        Assert.Equal(RoundFixtures.Hand(deal.State).Cards[0], RoundFixtures.CardView(deal.View).Dealer);
        Assert.Empty(RoundFixtures.CardView(deal.View).RevealedChoices);
        Assert.Null(RoundFixtures.CardView(deal.View).SelectedCardIndex);
        Assert.Null(RoundFixtures.CardView(deal.View).LastOutcome);

        var pick = _engine.Apply(game, deal.State, RoundAction.PlayGamble.From(new HigherCardAction("pick", 2)), new Tape());
        Assert.Equal(RoundFixtures.Hand(deal.State).Cards.Skip(1), RoundFixtures.CardView(pick.View).RevealedChoices);
        Assert.Equal(2, RoundFixtures.CardView(pick.View).SelectedCardIndex);
        Assert.Equal(4, RoundFixtures.CardView(pick.View).RemainingAttempts);

        var nextDeal = _engine.Apply(game, pick.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), new Tape(0, 0, 0, 0, 0));
        Assert.Empty(RoundFixtures.CardView(nextDeal.View).RevealedChoices);
        Assert.Null(RoundFixtures.CardView(nextDeal.View).SelectedCardIndex);
        Assert.Null(RoundFixtures.CardView(nextDeal.View).LastOutcome);
    }

    [Fact]
    public void SpinCap_IsAppliedBeforeTheGambleAndDoesNotClipItsFinalPayout()
    {
        var game = new GameDefinitionBuilder(RoundFixtures.Game(maximumAttempts: 1))
        {
            Policies = new GamePolicies { WinLimit = new TotalStakeWinLimit(1) }
        }.Build();
        var start = RoundFixtures.Start(_engine, game);
        Assert.Equal(200, start.State.Spin.RawPayoutUnits);
        Assert.Equal(100, start.State.PendingPayoutUnits);

        var deal = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), new Tape(0, 0, 0, 0, 0));
        var pick = _engine.Apply(game, deal.State, RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), new Tape());

        Assert.Equal(200, pick.State.FinalPayoutUnits);
        Assert.Equal(100, RoundFixtures.Hand(pick.State).InitialAmountUnits);
    }

    [Fact]
    public async Task SharedEngine_KeepsConcurrentRoundStatesAndDrawIdentitiesIndependent()
    {
        var game = RoundFixtures.Game(maximumAttempts: 1);
        var rounds = await Task.WhenAll(Enumerable.Range(0, 16).Select(index => Task.Run(() =>
        {
            var recording = new RecordingDrawSource(new Tape(0, 0, 0, 0, 0, 0, 0, 0));
            var start = _engine.Apply(game, null, new RoundAction.Start($"parallel-{index}", 100), recording);
            var deal = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), recording);
            var result = _engine.Apply(game, deal.State, RoundAction.PlayGamble.From(new HigherCardAction("pick", index % 4)), recording);
            return (result.State, Draws: recording.Snapshot());
        })));

        Assert.Equal(16, rounds.Select(round => round.State.RoundId).Distinct().Count());
        Assert.Equal(16 * 8, rounds.SelectMany(round => round.Draws).Select(draw => (draw.Request.EvaluationId, draw.Request.Ordinal)).Distinct().Count());
        Assert.All(rounds, round =>
        {
            Assert.Equal(RoundPhase.Completed, round.State.Phase);
            Assert.Equal(400, round.State.FinalPayoutUnits);
            _engine.ValidateState(game, round.State);
        });
    }
}
