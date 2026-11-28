using System.Collections.Immutable;
using System.Numerics;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;

namespace Talgha.SlotEngine.Wins;

internal static class WinAwardValidator
{
    internal static long ValidateAndTotal(GameDefinition game, ImmutableArray<WinAward> wins, SymbolBoard grid, long maximumBasePayout)
    {
        BigInteger total = ValidateEvidence(wins, grid, game);
        if (total > maximumBasePayout)
        {
            throw new InvalidOperationException("Win evaluator exceeded its declared base payout bound.");
        }
        return checked((long)total);
    }

    internal static BigInteger ValidateEvidence(ImmutableArray<WinAward> wins, SymbolBoard grid, GameDefinition? game = null)
    {
        if (wins.IsDefault)
        {
            throw new InvalidOperationException("Win evaluator returned uninitialized awards.");
        }

        BigInteger total = 0;
        foreach (var win in wins)
        {
            ValidateAward(win, game);
            var positions = ValidateContributingPositions(win, grid);
            ValidateWildPositions(win, grid, positions, game);
            total += win.BasePayoutUnits;
        }
        return total;
    }

    private static void ValidateAward(WinAward win, GameDefinition? game)
    {
        if (win is null || win.BasePayoutUnits <= 0 || win.MatchCount <= 0 || win.Positions.IsDefaultOrEmpty)
        {
            throw new InvalidOperationException("An ordinary award needs a positive payout, match count, and contributing positions.");
        }

        if (win.PaylineId is int id && (id < 0 || win.PaytableMultiplier <= 0 || win.MatchCount != win.Positions.Length))
        {
            throw new InvalidOperationException($"Payline {id} needs a positive multiplier and one position per contributing match.");
        }

        if (game is not null && !game.PayingSymbolSet.Contains(win.Symbol))
        {
            throw new InvalidOperationException($"Win evaluator awarded undeclared paying symbol {win.Symbol.Value}.");
        }
    }

    private static HashSet<GridPosition> ValidateContributingPositions(WinAward win, SymbolBoard grid)
    {
        var positions = new HashSet<GridPosition>();
        foreach (var position in win.Positions)
        {
            if (!grid.Contains(position))
            {
                string source = win.PaylineId is int paylineId ? $"payline {paylineId}" : "custom evaluator";
                throw new InvalidOperationException(
                    $"Award for symbol {win.Symbol.Value} ({source}) contains an out-of-bounds position at reel {position.Reel}, row {position.Row}.");
            }
            if (!positions.Add(position))
            {
                throw new InvalidOperationException("An ordinary award must contain unique contributing positions.");
            }
        }
        return positions;
    }

    private static void ValidateWildPositions(
        WinAward win,
        SymbolBoard grid,
        HashSet<GridPosition> remainingPositions,
        GameDefinition? game)
    {
        if (win.WildPositions.IsDefault)
        {
            throw new InvalidOperationException("Wild positions must be supplied for an ordinary award.");
        }
        foreach (var wild in win.WildPositions)
        {
            // Consuming positions rejects both repeated wilds and positions outside the award.
            if (!remainingPositions.Remove(wild))
            {
                throw new InvalidOperationException("Wild positions must each identify a distinct position in the selected award.");
            }
            if (game is not null && (!game.SubstitutionSymbolSet.Contains(grid[wild.Reel, wild.Row].Symbol)
                || !game.SubstitutionSymbolSet.Contains(win.Symbol)))
            {
                throw new InvalidOperationException("Win evaluator used an undeclared substitution symbol.");
            }
        }
    }
}
