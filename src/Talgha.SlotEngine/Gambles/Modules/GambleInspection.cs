using System.Collections.Immutable;
using System.Text.Json;

namespace Talgha.SlotEngine.Gambles.Modules;

/// <summary>Validated module summary and player-visible data. View must never contain unrevealed outcomes.</summary>
public sealed record GambleInspection(
    long AmountUnits,
    bool IsCompleted,
    ImmutableArray<string> AllowedActions,
    JsonElement View);
