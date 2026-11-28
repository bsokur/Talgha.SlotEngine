using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Limits;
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
        var start = RoundFixtures.Start(_engine, game);

        Assert.Equal(200, start.State.Spin.TotalPayoutUnits);
        Assert.Equal(200, start.State.PendingPayoutUnits);
        Assert.Null(start.State.FinalPayoutUnits);
        Assert.Equal(RoundPhase.GambleReady, start.State.Phase);
        Assert.Equal(1, start.State.Revision);
        Assert.Equal(3, start.Draws.Length);
        Assert.Equal([RoundActionKind.Deal, RoundActionKind.Collect], start.View.AllowedActions);

        var deal = _engine.Apply(game, start.State, new RoundAction.Deal(), new Tape(0, 0, 0, 0, 0));
        Assert.Equal(RoundPhase.AwaitingPick, deal.State.Phase);
        Assert.Equal(2, deal.State.Revision);
        Assert.Equal(5, deal.Draws.Length);
        Assert.Equal([RoundActionKind.Pick], deal.View.AllowedActions);

        var pick = _engine.Apply(game, deal.State, new RoundAction.Pick(0), new Tape());
        Assert.Equal(GambleOutcome.Won, pick.State.Gamble!.LastOutcome);
        Assert.Equal(400, pick.State.PendingPayoutUnits);
        Assert.Equal(RoundPhase.GambleReady, pick.State.Phase);
        Assert.Equal(3, pick.State.Revision);
        Assert.Empty(pick.Draws);

        var collect = _engine.Apply(game, pick.State, new RoundAction.Collect(), new Tape());
        Assert.Equal(RoundPhase.Completed, collect.State.Phase);
        Assert.Equal(0, collect.State.PendingPayoutUnits);
        Assert.Equal(400, collect.State.FinalPayoutUnits);
        Assert.Equal(400, collect.View.FinalPayoutUnits);
        Assert.Equal(4, collect.State.Revision);
        Assert.Empty(collect.View.AllowedActions);
        Assert.Empty(collect.Draws);

        // Previous snapshots remain unchanged as the round progresses.
        Assert.Equal(GambleStatus.Ready, start.State.Gamble!.Status);
        Assert.Empty(start.State.Gamble.Cards);
        Assert.Equal(GambleStatus.AwaitingPick, deal.State.Gamble!.Status);
        Assert.Null(deal.State.Gamble.SelectedCardIndex);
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
        Assert.Null(result.State.Gamble);
        Assert.Null(result.View.Gamble);
        Assert.Empty(result.View.AllowedActions);
        _engine.ValidateState(game, result.State);
    }

    [Fact]
    public void CollectionBeforeDealing_CompletesWithoutDrawingCards()
    {
        var game = RoundFixtures.Game();
        var start = RoundFixtures.Start(_engine, game);
        var source = new Tape();

        var result = _engine.Apply(game, start.State, new RoundAction.Collect(), source);

        Assert.Equal(200, result.State.FinalPayoutUnits);
        Assert.Equal(GambleStatus.Collected, result.State.Gamble!.Status);
        Assert.Empty(result.State.Gamble.Cards);
        Assert.Empty(result.Draws);
        Assert.Equal(0, source.Used);
    }

    [Fact]
    public void CommittedDeal_OnlyAllowsOneValidPick()
    {
        var game = RoundFixtures.Game();
        var start = RoundFixtures.Start(_engine, game);
        var deal = _engine.Apply(game, start.State, new RoundAction.Deal(), new Tape(0, 0, 0, 0, 0));
        var source = new Tape();

        Assert.Throws<InvalidOperationException>(() => _engine.Apply(game, deal.State, new RoundAction.Collect(), source));
        Assert.Throws<InvalidOperationException>(() => _engine.Apply(game, deal.State, new RoundAction.Deal(), source));
        Assert.Throws<InvalidOperationException>(() => _engine.Apply(game, deal.State, new RoundAction.Start("other", 100), source));
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, deal.State, new RoundAction.Pick(-1), source));
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, deal.State, new RoundAction.Pick(4), source));
        Assert.Equal(0, source.Used);

        var picked = _engine.Apply(game, deal.State, new RoundAction.Pick(0), source);
        Assert.Throws<InvalidOperationException>(() => _engine.Apply(game, picked.State, new RoundAction.Pick(0), source));
    }

    [Theory]
    [InlineData(0, 0, GambleOutcome.Won, 400)]
    [InlineData(0, 12, GambleOutcome.Tied, 200)]
    [InlineData(12, 0, GambleOutcome.Lost, 0)]
    public void FinalAttempt_CompletesWithCalculatedPayout(int dealerDraw, int playerDraw, GambleOutcome outcome, long payout)
    {
        var game = RoundFixtures.Game(maximumAttempts: 1);
        var start = RoundFixtures.Start(_engine, game);
        var deal = _engine.Apply(game, start.State, new RoundAction.Deal(), new Tape(dealerDraw, playerDraw, 0, 0, 0));

        var result = _engine.Apply(game, deal.State, new RoundAction.Pick(0), new Tape());

        Assert.Equal(outcome, result.State.Gamble!.LastOutcome);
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
        var deal = _engine.Apply(game, start.State, new RoundAction.Deal(), new Tape(0, 0, 0, 0, 0));

        var result = _engine.Apply(game, deal.State, new RoundAction.Pick(0), new Tape());

        Assert.Equal(RoundPhase.Completed, result.State.Phase);
        Assert.Equal(400, result.State.FinalPayoutUnits);
        Assert.Equal(1, result.State.Gamble!.AttemptsUsed);
    }

    [Fact]
    public void CompletedRound_RejectsAllFurtherActions()
    {
        var game = RoundFixtures.Game();
        var start = RoundFixtures.Start(_engine, game);
        var complete = _engine.Apply(game, start.State, new RoundAction.Collect(), new Tape());
        RoundAction[] actions = [new RoundAction.Deal(), new RoundAction.Pick(0), new RoundAction.Collect(), new RoundAction.Start("new", 100)];
        foreach (var action in actions)
        {
            Assert.Throws<InvalidOperationException>(() => _engine.Apply(game, complete.State, action, new Tape()));
        }
    }

    [Fact]
    public void StartRequiresOptInValidStakeAndIdentityBeforeDrawing()
    {
        var game = RoundFixtures.Game();
        var legacy = new GameDefinitionBuilder(game) { RoundRules = null }.Build();
        var source = new Tape();

        Assert.Throws<InvalidOperationException>(() => _engine.Apply(legacy, null, new RoundAction.Start("legacy", 100), source));
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, null, new RoundAction.Start(" ", 100), source));
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, null, new RoundAction.Start("round-\uD800", 100), source));
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, null, new RoundAction.Start("bad-stake", 99), source));
        Assert.Throws<ArgumentNullException>(() => _engine.Apply(game, null, new RoundAction.Deal(), source));
        Assert.Equal(0, source.Used);
    }

    [Fact]
    public void PublicView_RevealsDealerBeforePickAndChoicesOnlyAfterPick()
    {
        var game = RoundFixtures.Game();
        var start = RoundFixtures.Start(_engine, game);
        Assert.Null(start.View.Gamble!.Dealer);
        Assert.Empty(start.View.Gamble.RevealedChoices);

        var deal = _engine.Apply(game, start.State, new RoundAction.Deal(), new Tape(0, 0, 0, 0, 0));
        Assert.Equal(deal.State.Gamble!.Cards[0], deal.View.Gamble!.Dealer);
        Assert.Empty(deal.View.Gamble.RevealedChoices);
        Assert.Null(deal.View.Gamble.SelectedCardIndex);
        Assert.Null(deal.View.Gamble.LastOutcome);

        var pick = _engine.Apply(game, deal.State, new RoundAction.Pick(2), new Tape());
        Assert.Equal(deal.State.Gamble.Cards.Skip(1), pick.View.Gamble!.RevealedChoices);
        Assert.Equal(2, pick.View.Gamble.SelectedCardIndex);
        Assert.Equal(4, pick.View.Gamble.RemainingAttempts);

        var nextDeal = _engine.Apply(game, pick.State, new RoundAction.Deal(), new Tape(0, 0, 0, 0, 0));
        Assert.Empty(nextDeal.View.Gamble!.RevealedChoices);
        Assert.Null(nextDeal.View.Gamble.SelectedCardIndex);
        Assert.Null(nextDeal.View.Gamble.LastOutcome);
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

        var deal = _engine.Apply(game, start.State, new RoundAction.Deal(), new Tape(0, 0, 0, 0, 0));
        var pick = _engine.Apply(game, deal.State, new RoundAction.Pick(0), new Tape());

        Assert.Equal(200, pick.State.FinalPayoutUnits);
        Assert.Equal(100, pick.State.Gamble!.InitialAmountUnits);
    }

    [Fact]
    public async Task SharedEngine_KeepsConcurrentRoundStatesAndDrawIdentitiesIndependent()
    {
        var game = RoundFixtures.Game(maximumAttempts: 1);
        var rounds = await Task.WhenAll(Enumerable.Range(0, 16).Select(index => Task.Run(() =>
        {
            var start = _engine.Apply(game, null, new RoundAction.Start($"parallel-{index}", 100), new Tape(0, 0, 0));
            var deal = _engine.Apply(game, start.State, new RoundAction.Deal(), new Tape(0, 0, 0, 0, 0));
            var result = _engine.Apply(game, deal.State, new RoundAction.Pick(index % 4), new Tape());
            return (result.State, Draws: start.Draws.AddRange(deal.Draws));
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
