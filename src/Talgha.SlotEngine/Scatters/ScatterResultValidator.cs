using System.Collections.Immutable;
using System.Numerics;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;

namespace Talgha.SlotEngine.Scatters;

internal static class ScatterResultValidator
{
    private const string InvalidResultMessage = "Invalid scatter identity, count, payout, or positions.";

    internal static long ValidateAndTotal(GameDefinition game, ImmutableArray<ScatterResult> results, SymbolBoard originalGrid, long maximumScatterAward)
    {
        BigInteger total = ValidateEvidence(results, originalGrid, game);
        if (total > maximumScatterAward)
        {
            throw new InvalidOperationException("Scatter evaluator exceeded its declared payout bound.");
        }
        return checked((long)total);
    }

    internal static BigInteger ValidateEvidence(ImmutableArray<ScatterResult> results, SymbolBoard originalGrid, GameDefinition? game = null)
    {
        if (results.IsDefault)
        {
            throw new InvalidOperationException("Scatter evaluator returned uninitialized results.");
        }
        if (results.IsEmpty)
        {
            return BigInteger.Zero;
        }

        var seen = new HashSet<SymbolId>();
        BigInteger total = 0;
        foreach (var result in results)
        {
            ValidateIdentity(result, seen, game);
            ValidateCountAndPayout(result);
            ValidateGridEvidence(result, originalGrid);
            total += result.BasePayoutUnits;
        }
        return total;
    }

    private static void ValidateIdentity(ScatterResult result, HashSet<SymbolId> seen, GameDefinition? game)
    {
        if (result is null || !seen.Add(result.Symbol)
            || (game is not null && !game.ScatterSymbolSet.Contains(result.Symbol)))
        {
            throw new InvalidOperationException(InvalidResultMessage);
        }
    }

    private static void ValidateCountAndPayout(ScatterResult result)
    {
        if (result.Count < 0 || result.BasePayoutUnits < 0 || result.Positions.IsDefault
            || result.Count != result.Positions.Length || result.Positions.Distinct().Count() != result.Count
            || (result.Count == 0 && result.BasePayoutUnits != 0))
        {
            throw new InvalidOperationException(InvalidResultMessage);
        }
    }

    private static void ValidateGridEvidence(ScatterResult result, SymbolBoard originalGrid)
    {
        foreach (var position in result.Positions)
        {
            if (!originalGrid.Contains(position))
            {
                throw new InvalidOperationException(
                    $"Scatter {result.Symbol.Value} contains an out-of-bounds position at reel {position.Reel}, row {position.Row}.");
            }
            if (originalGrid[position.Reel, position.Row].Symbol != result.Symbol)
            {
                throw new InvalidOperationException("Scatter evidence must identify the original scatter symbol.");
            }
        }
    }
}
