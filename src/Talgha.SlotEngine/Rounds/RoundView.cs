using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Rounds;

/// <summary>Player-visible game information, with no hidden cards or draw transcript.</summary>
public sealed record RoundView(
    string RoundId,
    long Revision,
    RoundPhase Phase,
    SpinEvaluation Spin,
    GambleView? Gamble,
    long PendingPayoutUnits,
    long? FinalPayoutUnits,
    ImmutableArray<RoundActionKind> AllowedActions)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GambleFeatureView? Feature { get; init; }
}
