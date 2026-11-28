using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Limits;
using Talgha.SlotEngine.Scatters;
using Talgha.SlotEngine.Wilds;
using Talgha.SlotEngine.Wins;

namespace Talgha.SlotEngine.Configuration;

/// <summary>
/// Policy selections used while constructing a game. Null selects the engine's ordinary default
/// for that policy. The resulting definition exposes the resolved policies directly.
/// </summary>
public sealed record GamePolicies
{
    public IGridGenerator? GridGenerator { get; init; }
    public IWinEvaluator? Wins { get; init; }
    public IScatterEvaluator? Scatters { get; init; }
    public IWinLimitPolicy? WinLimit { get; init; }
    public ExpandingWildPolicy? ExpandingWilds { get; init; }
}
