using System.Text.Json.Serialization;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Rounds;

/// <summary>
/// Immutable private state. Contains hidden cards; never expose this to a player or accept it from one.
/// The host owns authenticity, durable storage, concurrency, and settlement. Revision counts accepted actions.
/// </summary>
public sealed record RoundState(
    string RoundId,
    string RulesKey,
    long Revision,
    SpinEvaluation Spin,
    GambleState? Gamble)
{
    /// <summary>Version 2 module snapshot; legacy rounds retain Gamble instead.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GambleFeatureState? Feature { get; init; }

    [JsonIgnore]
    public RoundPhase Phase
    {
        get
        {
            if (Feature is { } feature)
            {
                return feature.IsCompleted ? RoundPhase.Completed : RoundPhase.GambleActive;
            }
            return Gamble?.Status switch
            {
                GambleStatus.Ready => RoundPhase.GambleReady,
                GambleStatus.AwaitingPick => RoundPhase.AwaitingPick,
                null or GambleStatus.Collected or GambleStatus.Lost => RoundPhase.Completed,
                _ => throw new InvalidOperationException("Unknown gamble status.")
            };
        }
    }

    [JsonIgnore]
    public long PendingPayoutUnits => Phase == RoundPhase.Completed ? 0 : CurrentAmountUnits;

    /// <summary>Gross final entitlement, including zero for a loss; null while gameplay is unfinished. Not a payment receipt.</summary>
    [JsonIgnore]
    public long? FinalPayoutUnits => Phase == RoundPhase.Completed ? CurrentAmountUnits : null;

    private long CurrentAmountUnits => Feature is { } feature
        ? checked(feature.RetainedPayoutUnits + feature.AmountUnits)
        : Gamble?.AmountUnits ?? Spin.TotalPayoutUnits;
}
