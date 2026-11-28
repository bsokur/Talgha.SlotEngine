using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Limits;
using Talgha.SlotEngine.Scatters;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Limits;

public sealed class PayoutAccountingTests
{
    [Theory]
    [InlineData(6, 600, 400)]
    [InlineData(20, 1000, 0)]
    public void WinCap_PreservesRawLineAndScatterEvidence(long cap, long payable, long adjustment)
    {
        var game = new GameDefinition(
            gameId: "cap-accounting",
            mathVersion: "test-1",
            visibleRows: 3,
            symbols: [A, S, T],
            reels: Enumerable.Range(0, 3).Select(_ => new ReelStrip([A, S, T])),
            paylines: [new Payline(0, [0, 0, 0])],
            paytable: [new PaytableEntry(A, 3, 5)],
            bets: new BetDefinition([100]),
            winLimit: new TotalStakeWinLimit(cap),
            scatters: new GridScatterPolicy([new ScatterRule(S, [new(3, 2)]), new ScatterRule(T, [new(3, 3)])]));
        var draws = new Tape(0, 0, 0);

        var result = new SlotEngine().Evaluate(game, new("capped", 100), draws);

        Assert.Equal(500, Assert.Single(result.LineAwards).BasePayoutUnits);
        Assert.Equal(500, result.ScatterAwards.Sum(award => award.BasePayoutUnits));
        Assert.Equal(1000, result.RawPayoutUnits);
        Assert.Equal(payable, result.TotalPayoutUnits);
        Assert.Equal(adjustment, result.CapAdjustmentUnits);
        Assert.Equal(result.RawPayoutUnits, result.TotalPayoutUnits + result.CapAdjustmentUnits);
        Assert.Equal(3, draws.Used);
    }

    [Fact]
    public void CombinedLineAndTwoScatterBounds_CannotOverflowBeforeApplyingCap()
    {
        long stake = long.MaxValue / 4;
        Assert.Throws<ArgumentException>(() => new GameDefinition(
            gameId: "overflow",
            mathVersion: "test-1",
            visibleRows: 3,
            symbols: [A, S, T],
            reels: [new ReelStrip([A, S, T])],
            paylines: [new Payline(0, [0])],
            paytable: [new PaytableEntry(A, 1, 1)],
            bets: new BetDefinition([stake]),
            winLimit: new TotalStakeWinLimit(1),
            scatters: new GridScatterPolicy([new ScatterRule(S, [new(1, 2)]), new ScatterRule(T, [new(1, 2)])])));
    }
}
