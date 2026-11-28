using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Scatters;
using Talgha.SlotEngine.Wilds;
using Talgha.SlotEngine.Wins;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Wilds;

public sealed class ExpandingWildTests
{
    [Fact]
    public void EligibleVisibleWilds_ExpandWholeReelsAndPreserveOriginalScatterEvidence()
    {
        var game = Create();
        var draws = new Tape(0, 0, 0, 0, 0);

        var result = new SlotEngine().Evaluate(game, new("expanded", 100), draws);

        Assert.Equal(5, draws.Used);
        Assert.Equal(new[] { 1, 3 }, result.ExpandedReels);
        foreach (int reel in result.ExpandedReels)
        {
            for (int row = 0; row < 4; row++)
            {
                Assert.Equal(W, result.EvaluatedGrid[reel, row].Symbol);
                Assert.Equal(result.OriginalGrid[reel, row].Id, result.EvaluatedGrid[reel, row].Id);
            }
        }
        Assert.Equal(C, result.EvaluatedGrid[0, 1].Symbol); // Wild on reel zero is ineligible.
        Assert.Equal(W, result.OriginalGrid[0, 3].Symbol);
        Assert.Equal(S, result.OriginalGrid[1, 2].Symbol);
        Assert.Equal(W, result.EvaluatedGrid[1, 2].Symbol);
        var scatter = Assert.Single(result.ScatterAwards);
        Assert.Equal(S, scatter.Symbol);
        Assert.Equal(2, scatter.Count);
        Assert.Equal(200, scatter.BasePayoutUnits);
        Assert.Contains(new GridPosition(1, 2), scatter.Positions);
        Assert.Equal(1000, Assert.Single(result.LineAwards).BasePayoutUnits);
        Assert.Equal(1200, result.TotalPayoutUnits);
    }

    [Fact]
    public void ExpansionWithoutAnyLineWin_StillFollowsTheConfiguredAlwaysExpandRule()
    {
        var game = new GameDefinition(
            gameId: "expand-losing",
            mathVersion: "test-1",
            visibleRows: 4,
            symbols: [A, C, W],
            reels: [new([C]), new([C, W, C, C]), new([C]), new([C]), new([C])],
            paylines: [new Payline(0, [0, 0, 0, 0, 0])],
            paytable: [new PaytableEntry(A, 3, 10)],
            bets: new BetDefinition([100]),
            wins: new PaylineWinEvaluator(new OrdinaryWildSubstitution([W], [A]), new HighestPayingAward()),
            expandingWilds: new ExpandingWildPolicy(W, [1, 2, 3]));

        var result = new SlotEngine().Evaluate(game, new("expand-loss", 100), new Zeros());

        Assert.Equal(new[] { 1 }, result.ExpandedReels);
        Assert.Empty(result.LineAwards);
        Assert.Equal(0, result.TotalPayoutUnits);
    }

    private static GameDefinition Create() => new(
        gameId: "expanded-scatter",
        mathVersion: "test-1",
        visibleRows: 4,
        symbols: [A, C, W, S],
        reels: [new([A, C, C, W]), new([C, W, S, C]), new([A, C, C, C]), new([C, C, W, C]), new([A, S, C, C])],
        paylines: [new Payline(0, [0, 0, 0, 0, 0])],
        paytable: [new PaytableEntry(A, 5, 10)],
        bets: new BetDefinition([100]),
        wins: new PaylineWinEvaluator(new OrdinaryWildSubstitution([W], [A]), new HighestPayingAward()),
        scatters: new GridScatterPolicy([new ScatterRule(S, [new(2, 2)])]),
        expandingWilds: new ExpandingWildPolicy(W, [1, 2, 3]));
}
