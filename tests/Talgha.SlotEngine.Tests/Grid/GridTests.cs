using Talgha.SlotEngine.Grid;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Grid;

public sealed class GridTests
{
    [Fact]
    public void FiveByFourBoard_UsesFiveStopsAndWrapsAllFourRows()
    {
        var game = Fixture();
        var draws = new Tape(5, 4, 3, 2, 1);
        var result = new SlotEngine().Evaluate(game, new("wrap", 100), draws);

        Assert.Equal(5, draws.Used);
        Assert.Equal(5, result.OriginalGrid.ReelCount);
        Assert.Equal(4, result.OriginalGrid.RowCount);
        Assert.Equal(new[] { 5, 4, 3, 2, 1 }, result.InitialStops);
        Assert.Equal(new[] { T, A, B, C }, Enumerable.Range(0, 4).Select(row => result.OriginalGrid[0, row].Symbol));
        Assert.Equal(new[] { S, T, A, B }, Enumerable.Range(0, 4).Select(row => result.OriginalGrid[1, row].Symbol));
        Assert.Equal(result.OriginalGrid.Cells, result.EvaluatedGrid.Cells);
        Assert.Empty(result.ExpandedReels);
    }

    [Fact]
    public void NegativeCoordinatesAndSymbolIdsCannotBeConstructedOrCopied()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GridPosition(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GridPosition(0, 0) with { Row = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => A with { Value = -1 });
    }

    [Fact]
    public void Board_CapturesCellsAndValidatesCoordinatesAndUniqueIds()
    {
        var cells = new[] { new SymbolInstance(0, A), new SymbolInstance(1, B) };
        var board = new SymbolBoard(1, 2, cells);
        cells[0] = new(0, C);

        Assert.Equal(A, board[0, 0].Symbol);
        Assert.Throws<ArgumentOutOfRangeException>(() => board[0, 2]);
        Assert.Throws<ArgumentException>(() => new SymbolBoard(1, 2, [new(0, A), new(0, B)]));
    }
}
