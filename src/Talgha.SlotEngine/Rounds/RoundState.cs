using System.Text.Json.Serialization;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Rounds;

/// <summary>Private gameplay snapshot. The host owns storage, authenticity, concurrency, and settlement.</summary>
public sealed record RoundState(
    string RoundId,
    string RulesKey,
    long Revision,
    SpinEvaluation Spin)
{
    /// <summary>Private module state, including hidden cards; never accept it from or send it to a player.</summary>
    public GambleFeatureState? Feature { get; init; }

    [JsonIgnore]
    public RoundPhase Phase => Feature is { IsCompleted: false } ? RoundPhase.GambleActive : RoundPhase.Completed;

    [JsonIgnore]
    public long PendingPayoutUnits => Phase == RoundPhase.Completed ? 0 : CurrentAmountUnits;

    /// <summary>Complete final entitlement; null during gameplay. This is not a payment receipt.</summary>
    [JsonIgnore]
    public long? FinalPayoutUnits => Phase == RoundPhase.Completed ? CurrentAmountUnits : null;

    private long CurrentAmountUnits => Feature is { } feature
        ? checked(feature.RetainedPayoutUnits + feature.AmountUnits)
        : Spin.TotalPayoutUnits;
}
