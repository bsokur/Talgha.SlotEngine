using System.Collections.Immutable;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;

namespace Talgha.SlotEngine.Scatters;

/// <summary>One scatter type's eligible positions, count, and gross cash award. Non-paying counts are retained as evidence.</summary>
public sealed record ScatterResult(
    SymbolId Symbol,
    int Count,
    long BasePayoutUnits,
    ImmutableArray<GridPosition> Positions);
