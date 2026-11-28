using System.Collections.Immutable;
using System.Text.Json;

namespace Talgha.SlotEngine.Rounds;

/// <summary>Module-projected player information. Data never contains the private snapshot or random evidence.</summary>
public sealed record GambleFeatureView(
    string Type,
    long AmountUnits,
    bool IsCompleted,
    ImmutableArray<string> AllowedActions,
    JsonElement Data);
