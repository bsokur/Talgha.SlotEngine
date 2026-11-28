using System.Text.Json;

namespace Talgha.SlotEngine.Rounds;

/// <summary>Private module snapshot. Summary amounts and completion are checked against the module's typed state.</summary>
public sealed record GambleFeatureState(
    string ModuleKey,
    long InitialAmountUnits,
    long RetainedPayoutUnits,
    long Steps,
    long AmountUnits,
    bool IsCompleted,
    JsonElement Data);
