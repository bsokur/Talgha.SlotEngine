using System.Collections.Immutable;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Scatters;
using Talgha.SlotEngine.Wins;

namespace Talgha.SlotEngine.Spins;

/// <summary>Compares all v1 evidence fields after both results have passed validation.</summary>
internal static class SpinEvidenceComparer
{
    internal static bool AreEqual(SpinEvaluation first, SpinEvaluation second) =>
        first.EvaluationId == second.EvaluationId
        && first.GameId == second.GameId
        && first.MathVersion == second.MathVersion
        && first.GameFingerprint == second.GameFingerprint
        && first.EngineVersion == second.EngineVersion
        && first.RulesVersion == second.RulesVersion
        && first.StakeUnits == second.StakeUnits
        && first.RawPayoutUnits == second.RawPayoutUnits
        && first.TotalPayoutUnits == second.TotalPayoutUnits
        && first.CapAdjustmentUnits == second.CapAdjustmentUnits
        && first.EngineBuildId == second.EngineBuildId
        && first.InitialStops.AsSpan().SequenceEqual(second.InitialStops.AsSpan())
        && first.ExpandedReels.AsSpan().SequenceEqual(second.ExpandedReels.AsSpan())
        && BoardsMatch(first.OriginalGrid, second.OriginalGrid)
        && BoardsMatch(first.EvaluatedGrid, second.EvaluatedGrid)
        && LineAwardsMatch(first.LineAwards, second.LineAwards)
        && ScatterAwardsMatch(first.ScatterAwards, second.ScatterAwards);

    private static bool BoardsMatch(SymbolBoard first, SymbolBoard second) =>
        first.ReelCount == second.ReelCount
        && first.RowCount == second.RowCount
        && first.Cells.AsSpan().SequenceEqual(second.Cells.AsSpan());

    private static bool LineAwardsMatch(ImmutableArray<WinAward> first, ImmutableArray<WinAward> second)
    {
        if (first.Length != second.Length)
        {
            return false;
        }

        for (int index = 0; index < first.Length; index++)
        {
            var left = first[index];
            var right = second[index];
            if (left.PaylineId != right.PaylineId || left.Symbol != right.Symbol
                || left.MatchCount != right.MatchCount || left.PaytableMultiplier != right.PaytableMultiplier
                || left.BasePayoutUnits != right.BasePayoutUnits
                || !left.Positions.AsSpan().SequenceEqual(right.Positions.AsSpan())
                || !left.WildPositions.AsSpan().SequenceEqual(right.WildPositions.AsSpan()))
            {
                return false;
            }
        }
        return true;
    }

    private static bool ScatterAwardsMatch(ImmutableArray<ScatterResult> first, ImmutableArray<ScatterResult> second)
    {
        if (first.Length != second.Length)
        {
            return false;
        }

        for (int index = 0; index < first.Length; index++)
        {
            var left = first[index];
            var right = second[index];
            if (left.Symbol != right.Symbol || left.Count != right.Count || left.BasePayoutUnits != right.BasePayoutUnits
                || !left.Positions.AsSpan().SequenceEqual(right.Positions.AsSpan()))
            {
                return false;
            }
        }
        return true;
    }
}
