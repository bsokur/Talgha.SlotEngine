using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Grid;

internal static class SymbolBoardValidator
{
    internal static void Validate(GameDefinition game, GeneratedGrid generated)
    {
        if (generated?.Grid is null)
        {
            throw new InvalidOperationException("Grid generator returned no board.");
        }

        var grid = generated.Grid;
        if (grid.ReelCount != game.ReelCount || grid.RowCount != game.VisibleRows
            || grid.Cells.Any(cell => !game.HasSymbol(cell.Symbol)))
        {
            throw new InvalidOperationException("Grid generator returned invalid dimensions or undeclared symbols.");
        }

        if (generated.ReelStops.IsDefault || generated.ReelStops.Length != game.ReelCount)
        {
            throw new InvalidOperationException("Grid generator must return exactly one stop per reel.");
        }

        for (int reel = 0; reel < game.ReelCount; reel++)
        {
            if (generated.ReelStops[reel] < 0 || generated.ReelStops[reel] >= game.Reels[reel].Length)
            {
                throw new InvalidOperationException("Grid generator returned an invalid reel stop.");
            }
        }
    }
}
