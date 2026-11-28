using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Wilds;
using Talgha.SlotEngine.Wins;

namespace Talgha.SlotEngine.Tests.Fixtures;

internal static class EngineFixtures
{
    internal static readonly SymbolId A = new(1);
    internal static readonly SymbolId B = new(2);
    internal static readonly SymbolId C = new(3);
    internal static readonly SymbolId W = new(7);
    internal static readonly SymbolId S = new(8);
    internal static readonly SymbolId T = new(9);

    internal static string ReadSampleJson(string name)
    {
        using var stream = typeof(EngineFixtures).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Sample resource '{name}' is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static GameDefinition LoadSample(string name) => GamePackageLoader.Load(ReadSampleJson(name));

    internal static GameDefinition Fixture() =>
        new(
            gameId: "plain-five-reels",
            mathVersion: "test-1",
            visibleRows: 4,
            symbols: [A, B, C, W, S, T],
            reels: Enumerable.Range(0, 5).Select(_ => new ReelStrip([A, B, C, W, S, T])),
            paylines: [new Payline(0, [0, 0, 0, 0, 0])],
            paytable: [new PaytableEntry(A, 3, 5), new PaytableEntry(B, 3, 3)],
            bets: new BetDefinition([100, 200]));

    internal static GameDefinition WildGame(
        IEnumerable<PaytableEntry>? paytable = null,
        IEnumerable<SymbolId>? priority = null,
        int rows = 1,
        IEnumerable<Payline>? lines = null) =>
        new(
            gameId: "wild-test",
            mathVersion: "test-1",
            visibleRows: rows,
            symbols: [A, B, C, W, S],
            reels: Enumerable.Range(0, 5).Select(_ => new ReelStrip([A, B, C, W, S])),
            paylines: lines ?? [new Payline(0, [0, 0, 0, 0, 0])],
            paytable: paytable ?? [new PaytableEntry(A, 3, 10), new PaytableEntry(B, 5, 4)],
            bets: new BetDefinition([100]),
            wins: new PaylineWinEvaluator(new OrdinaryWildSubstitution([W], [A, B]), new HighestPayingAward(priority)));

    internal static GameDefinition TinyGame() =>
        new(
            gameId: "independent-five-reel-fixture",
            mathVersion: "test-1",
            visibleRows: 1,
            symbols: [A, B],
            reels: Enumerable.Range(0, 5).Select(_ => new ReelStrip([A, A, B])),
            paylines: [new Payline(0, [0, 0, 0, 0, 0])],
            paytable: [new(A, 3, 2), new(A, 4, 4), new(A, 5, 8), new(B, 3, 3), new(B, 4, 6), new(B, 5, 12)],
            bets: new BetDefinition([100, 200]));

    internal static SymbolBoard Board(params SymbolId[] symbols) =>
        new(
            symbols.Length,
            1,
            symbols.Select((symbol, id) => new SymbolInstance(id, symbol)));

    internal sealed class Tape(params int[] values) : IRandomDrawSource
    {
        private int _index;
        public int Used => _index;
        public int Next(DrawRequest request) => _index < values.Length ? values[_index++]
            : throw new InvalidOperationException($"Test tape exhausted at {request.Purpose}.");
    }

    internal sealed class Zeros : IRandomDrawSource
    {
        public int Next(DrawRequest request) => 0;
    }
}
