using System.Collections.Immutable;
using System.Text.Json;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Scatters;
using Talgha.SlotEngine.Spins.Validation;
using Talgha.SlotEngine.Wins;

namespace Talgha.SlotEngine.Spins;

/// <summary>One complete spin. Awards are gross amounts before any explicit spin cap; TotalPayoutUnits is payable.</summary>
/// <remarks>Use <see cref="ISlotEngine.Evaluate"/> for a new outcome and <see cref="SpinResultSerializer"/> to restore an archive.
/// The positional constructor and deconstructor retain their v1 parameter order.</remarks>
public sealed record SpinEvaluation(
    string EvaluationId,
    string GameId,
    string MathVersion,
    string GameFingerprint,
    string EngineVersion,
    string RulesVersion,
    long StakeUnits,
    ImmutableArray<int> InitialStops,
    SymbolBoard OriginalGrid,
    SymbolBoard EvaluatedGrid,
    ImmutableArray<int> ExpandedReels,
    ImmutableArray<WinAward> LineAwards,
    ImmutableArray<ScatterResult> ScatterAwards,
    long RawPayoutUnits,
    long TotalPayoutUnits,
    long CapAdjustmentUnits,
    Guid? EngineBuildId = null)
{
    /// <summary>Compares complete, validated v1 archive content, including board cells and all award arrays.</summary>
    /// <remarks>Use for replay verification. Both non-null operands are validated before comparison. Record equality retains the normal equality semantics of its members.</remarks>
    public bool HasSameEvidenceAs(SpinEvaluation? other)
    {
        if (other is null)
        {
            return false;
        }

        try
        {
            SpinResultValidator.Validate(this);
            SpinResultValidator.Validate(other);
        }
        catch (SpinResultValidationException error)
        {
            // Preserve the public comparison's archive-validation errors without serializing either result.
            throw new JsonException(error.Message, error.InnerException);
        }

        return SpinEvidenceComparer.AreEqual(this, other);
    }
}
