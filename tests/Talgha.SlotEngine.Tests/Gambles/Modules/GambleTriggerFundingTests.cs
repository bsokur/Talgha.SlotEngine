using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Gambles.Modules;

public sealed class GambleTriggerFundingTests
{
    private readonly ISlotEngine _engine = new SlotEngine();

    [Fact]
    public void ScatterTrigger_UsesOriginalSymbolsEvenWhenTheyHaveNoCashAward()
    {
        var game = ModularFixtures.Game(scatterTrigger: true, fixedAward: 25);
        var start = _engine.Apply(game, null, new RoundAction.Start("scatter-award", 100), new Tape(2, 2, 2, 1));

        Assert.Empty(start.State.Spin.ScatterAwards);
        Assert.Equal(0, start.State.Spin.TotalPayoutUnits);
        Assert.Equal(25, start.State.PendingPayoutUnits);
        Assert.Equal(0, start.State.Feature!.RetainedPayoutUnits);
        Assert.Equal(RoundPhase.GambleActive, start.State.Phase);

        var finish = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new ExternalChoiceModule.Choice(1)), new Tape());

        Assert.Equal(50, finish.State.FinalPayoutUnits);
    }

    [Fact]
    public void ScatterTrigger_WithoutEligibleFundingDoesNotInventWinnings()
    {
        var game = ModularFixtures.Game(scatterTrigger: true);
        var draws = new Tape(2, 2, 2);

        var result = _engine.Apply(game, null, new RoundAction.Start("unfunded", 100), draws);

        Assert.Null(result.State.Feature);
        Assert.Equal(0, result.State.FinalPayoutUnits);
        Assert.Equal(3, draws.Used);
    }

    [Fact]
    public void ScatterTrigger_DoesNotMatchAnUnrelatedLineWin()
    {
        var game = ModularFixtures.Game(scatterTrigger: true, fixedAward: 25);
        var draws = new Tape(0, 0, 0);

        var result = _engine.Apply(game, null, new RoundAction.Start("no-scatters", 100), draws);

        Assert.Null(result.State.Feature);
        Assert.Equal(200, result.State.FinalPayoutUnits);
        Assert.Equal(3, draws.Used);
    }

    [Theory]
    [InlineData(0, 200)]
    [InlineData(1, 300)]
    public void FixedAwardFunding_RetainsBaseWinAndAddsOnlyFinalFeaturePayout(int choice, long total)
    {
        var game = ModularFixtures.Game(fixedAward: 50);
        var start = _engine.Apply(game, null, new RoundAction.Start("additional-award", 100), new Tape(0, 0, 0, 1));

        Assert.Equal(200, start.State.Feature!.RetainedPayoutUnits);
        Assert.Equal(50, start.State.Feature.InitialAmountUnits);
        Assert.Null(start.State.FinalPayoutUnits);

        var finish = _engine.Apply(game, start.State, RoundAction.PlayGamble.From(new ExternalChoiceModule.Choice(choice)), new Tape());

        Assert.Equal(total, finish.State.FinalPayoutUnits);
        Assert.Equal(total, finish.View.FinalPayoutUnits);
    }

}
