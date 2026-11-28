using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Scatters;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Scatters;

public sealed class ScattersTests
{
    [Fact]
    public void TwoScatterSymbols_PayIndependentHighestThresholdsAlongsideLineWin()
    {
        var game = Create();
        var result = new SlotEngine().Evaluate(game, new("both-scatters", 100), new Zeros());

        Assert.Equal(2, result.ScatterAwards.Length);
        var first = Assert.Single(result.ScatterAwards, award => award.Symbol == S);
        var second = Assert.Single(result.ScatterAwards, award => award.Symbol == T);
        Assert.Equal(3, first.Count); // Two S symbols on each reel still count only once.
        Assert.Equal(3, second.Count);
        Assert.Equal(200, first.BasePayoutUnits);
        Assert.Equal(300, second.BasePayoutUnits);
        Assert.Equal(500, Assert.Single(result.LineAwards).BasePayoutUnits);
        Assert.Equal(1000, result.RawPayoutUnits);
        Assert.Equal(1000, result.TotalPayoutUnits);
    }

    [Fact]
    public void ScatterCounts_AreNotPooledAcrossDifferentSymbols()
    {
        var game = Create();
        var board = new SymbolBoard(3, 4, [
            new(0, S), new(1, C), new(2, C), new(3, C),
            new(4, T), new(5, C), new(6, C), new(7, C),
            new(8, T), new(9, C), new(10, C), new(11, C)]);

        var results = game.Scatters.Evaluate(game, board, 100);

        Assert.Equal(1, Assert.Single(results, award => award.Symbol == S).Count);
        Assert.Equal(2, Assert.Single(results, award => award.Symbol == T).Count);
        Assert.All(results, award => Assert.Equal(0, award.BasePayoutUnits));
    }

    [Fact]
    public void AllCellCounting_CanAwardForMultipleScattersOnOneReel()
    {
        var game = Create(atMostOnePerReel: false);
        var result = new SlotEngine().Evaluate(game, new("all-cells", 100), new Zeros());

        var award = Assert.Single(result.ScatterAwards, award => award.Symbol == S);
        Assert.Equal(6, award.Count);
        Assert.Equal(6, award.Positions.Length);
        Assert.Equal(700, award.BasePayoutUnits);
    }

    private static GameDefinition Create(bool atMostOnePerReel = true) => new(
        gameId: "two-scatters",
        mathVersion: "test-1",
        visibleRows: 4,
        symbols: [A, C, S, T],
        reels: Enumerable.Range(0, 3).Select(_ => new ReelStrip([S, S, T, A])),
        paylines: [new Payline(0, [3, 3, 3])],
        paytable: [new PaytableEntry(A, 3, 5)],
        bets: new BetDefinition([100]),
        scatters: new GridScatterPolicy([
            new ScatterRule(S, atMostOnePerReel ? [new(2, 1), new(3, 2)] : [new(3, 2), new(6, 7)], atMostOnePerReel),
            new ScatterRule(T, [new(3, 3)])]));
}
