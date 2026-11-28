namespace Talgha.SlotEngine.Randomness;

/// <summary>Identifies one bounded integer draw. Replay requires the evaluation ID, ordinal, purpose, and bound to match.</summary>
/// <param name="EvaluationId">Host-assigned unique identifier for this spin evaluation, retained across resumptions.</param>
/// <param name="Ordinal">Non-negative ordinal within this evaluation's draw sequence.</param>
/// <param name="Purpose">Nonblank, stable semantic identity of the draw within the game's replay protocol.</param>
/// <param name="ExclusiveUpperBound">Positive exclusive upper bound; valid draw values begin at zero.</param>
public sealed record DrawRequest(
    string EvaluationId,
    long Ordinal,
    string Purpose,
    int ExclusiveUpperBound)
{
    internal static void Validate(DrawRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        IdentityText.Require(request.EvaluationId, "request.EvaluationId");
        IdentityText.Require(request.Purpose, "request.Purpose");
        ArgumentOutOfRangeException.ThrowIfNegative(request.Ordinal);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.ExclusiveUpperBound);
    }
}
