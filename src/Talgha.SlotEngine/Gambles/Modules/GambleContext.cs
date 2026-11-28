namespace Talgha.SlotEngine.Gambles.Modules;

/// <summary>Engine-owned binding and progress supplied to a module. Steps excludes creation and counts accepted module actions.</summary>
public sealed record GambleContext(
    string GambleId,
    string SpinEvaluationId,
    long InitialAmountUnits,
    long Steps);
