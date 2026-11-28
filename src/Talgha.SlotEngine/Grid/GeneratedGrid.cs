using System.Collections.Immutable;

namespace Talgha.SlotEngine.Grid;

/// <summary>Original stopped board and zero-based stops in reel order.</summary>
public sealed record GeneratedGrid(SymbolBoard Grid, ImmutableArray<int> ReelStops);
