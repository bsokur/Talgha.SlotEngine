namespace Talgha.SlotEngine.Spins;

/// <summary>Host-assigned unique spin identity and total stake in integer accounting units.</summary>
public sealed record SpinRequest(string EvaluationId, long StakeUnits);
