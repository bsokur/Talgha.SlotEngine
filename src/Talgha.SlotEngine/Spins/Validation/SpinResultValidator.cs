using System.Numerics;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Scatters;
using Talgha.SlotEngine.Wins;

namespace Talgha.SlotEngine.Spins.Validation;

/// <summary>Checks archived result consistency without verifying game math or authorizing settlement.</summary>
internal static class SpinResultValidator
{
    internal static void Validate(SpinEvaluation result)
    {
        try
        {
            ValidateIdentity(result);
            ValidateStructure(result);
            ValidateExpansion(result);
            ValidatePayoutAccounting(result);
            ValidateAwardTotals(result);
        }
        catch (InvalidOperationException error)
        {
            throw new SpinResultValidationException(error.Message, error);
        }
    }

    private static void ValidateIdentity(SpinEvaluation result)
    {
        if (result.RulesVersion != SlotEngine.RulesVersion || !IdentityText.IsValid(result.EvaluationId)
            || !IdentityText.IsValid(result.GameId) || !IdentityText.IsValid(result.MathVersion)
            || !IdentityText.IsValid(result.GameFingerprint) || !IdentityText.IsValid(result.EngineVersion)
            || result.EngineBuildId == Guid.Empty)
        {
            throw new SpinResultValidationException("Result identity text is invalid or the rules version is unsupported.");
        }
    }

    private static void ValidateStructure(SpinEvaluation result)
    {
        if (result.OriginalGrid is null || result.EvaluatedGrid is null
            || result.OriginalGrid.ReelCount != result.EvaluatedGrid.ReelCount
            || result.OriginalGrid.RowCount != result.EvaluatedGrid.RowCount
            || result.InitialStops.IsDefault || result.InitialStops.Length != result.OriginalGrid.ReelCount
            || result.InitialStops.Any(stop => stop < 0)
            || result.ExpandedReels.IsDefault
            || result.LineAwards.IsDefault || result.ScatterAwards.IsDefault)
        {
            throw new SpinResultValidationException("Result boards, stops, expansion, or awards are invalid.");
        }
    }

    private static void ValidatePayoutAccounting(SpinEvaluation result)
    {
        if (result.StakeUnits <= 0 || result.RawPayoutUnits < 0 || result.TotalPayoutUnits < 0
            || result.TotalPayoutUnits > result.RawPayoutUnits
            || result.CapAdjustmentUnits != result.RawPayoutUnits - result.TotalPayoutUnits)
        {
            throw new SpinResultValidationException("Result payout accounting is inconsistent.");
        }
    }

    private static void ValidateAwardTotals(SpinEvaluation result)
    {
        BigInteger total = WinAwardValidator.ValidateEvidence(result.LineAwards, result.EvaluatedGrid)
            + ScatterResultValidator.ValidateEvidence(result.ScatterAwards, result.OriginalGrid);
        if (total != result.RawPayoutUnits)
        {
            throw new SpinResultValidationException("Itemized awards do not reconcile with raw payout.");
        }
    }

    private static void ValidateExpansion(SpinEvaluation result)
    {
        SymbolBoard original = result.OriginalGrid;
        SymbolBoard evaluated = result.EvaluatedGrid;
        if (result.ExpandedReels.IsEmpty)
        {
            if (!original.Cells.SequenceEqual(evaluated.Cells))
            {
                throw new SpinResultValidationException("The evaluated board changed without an expanded reel.");
            }
            return;
        }

        var expanded = result.ExpandedReels.ToHashSet();
        if (expanded.Count != result.ExpandedReels.Length || expanded.Any(reel => reel < 0 || reel >= original.ReelCount))
        {
            throw new SpinResultValidationException("Expanded reels must be unique board indices.");
        }

        var expansionSymbol = evaluated[result.ExpandedReels[0], 0].Symbol;
        for (int reel = 0; reel < original.ReelCount; reel++)
        {
            bool expands = expanded.Contains(reel);
            bool hasSource = false;
            for (int row = 0; row < original.RowCount; row++)
            {
                var before = original[reel, row];
                var after = evaluated[reel, row];
                if (before.Id != after.Id || after.Symbol != (expands ? expansionSymbol : before.Symbol))
                {
                    throw new SpinResultValidationException($"Evaluated cell at reel {reel}, row {row} is inconsistent with the expansion.");
                }
                hasSource |= before.Symbol == expansionSymbol;
            }
            if (expands && !hasSource)
            {
                throw new SpinResultValidationException($"Expanded reel {reel} has no original occurrence of the expansion symbol.");
            }
        }
    }
}
