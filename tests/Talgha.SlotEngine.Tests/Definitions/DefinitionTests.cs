using Talgha.SlotEngine.Definitions;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Definitions;

public sealed class DefinitionTests
{
    private static GameDefinition Create(
        IEnumerable<SymbolId>? symbols = null,
        IEnumerable<Payline>? paylines = null,
        IEnumerable<PaytableEntry>? payouts = null,
        BetDefinition? bets = null) => new(
            gameId: "validation-test",
            mathVersion: "1",
            visibleRows: 2,
            symbols: symbols ?? new[] { A },
            reels: Enumerable.Range(0, 3).Select(_ => new ReelStrip(new[] { A })),
            paylines: paylines ?? new[] { new Payline(0, new[] { 0, 0, 0 }) },
            paytable: payouts ?? new[] { new PaytableEntry(A, 3, 5) },
            bets: bets ?? new BetDefinition(new long[] { 100 }));

    [Fact]
    public void CollectionShapeIsValidatedBeforeReelSymbolReferences()
    {
        var error = Assert.Throws<ArgumentException>(() => Create(symbols: [B], paylines: [null!]));

        Assert.Equal("paylines", error.ParamName);
    }

    [Fact]
    public void Constructor_ShouldRejectGame_WhenReelUsesUndeclaredSymbol() =>
        Assert.Throws<ArgumentException>(() => Create(symbols: new[] { B }));

    [Fact]
    public void Constructor_ShouldRejectGame_WhenPaylinePathsAreDuplicated() =>
        Assert.Throws<ArgumentException>(() => Create(paylines: new[]
        {
            new Payline(0, new[] { 0, 0, 0 }), new Payline(1, new[] { 0, 0, 0 })
        }));

    [Fact]
    public void Constructor_ShouldRejectGame_WhenAwardsAreDuplicated() =>
        Assert.Throws<ArgumentException>(() => Create(payouts: new[]
        {
            new PaytableEntry(A, 3, 5), new PaytableEntry(A, 3, 6)
        }));

    [Fact]
    public void Constructor_ShouldRejectGame_WhenLongerMatchPaysLess() =>
        Assert.Throws<ArgumentException>(() => Create(payouts: new[]
        {
            new PaytableEntry(A, 2, 10), new PaytableEntry(A, 3, 5)
        }));

    [Fact]
    public void Constructor_ShouldRejectGame_WhenStakeCannotDivideAcrossLines() =>
        Assert.Throws<ArgumentException>(() => Create(
            paylines: new[] { new Payline(0, new[] { 0, 0, 0 }), new Payline(1, new[] { 1, 1, 1 }) },
            bets: new BetDefinition(new long[] { 101 })));
}
