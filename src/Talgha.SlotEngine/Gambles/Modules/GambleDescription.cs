using System.Collections.Immutable;

namespace Talgha.SlotEngine.Gambles.Modules;

/// <summary>Typed public projection produced by a module independently of its private state.</summary>
public sealed record GambleDescription<TView>(
    long AmountUnits,
    bool IsCompleted,
    ImmutableArray<string> AllowedActions,
    TView View);
