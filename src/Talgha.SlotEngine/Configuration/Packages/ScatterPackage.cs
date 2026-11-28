using Talgha.SlotEngine.Scatters;

namespace Talgha.SlotEngine.Configuration.Packages;

/// <summary>Cash-award thresholds for one scatter symbol, independently counted on the original grid.</summary>
public sealed class ScatterPackage
{
    public required int Symbol { get; init; }
    public required ScatterThreshold[] Thresholds { get; init; }
    public bool AtMostOnePerReel { get; init; } = true;
}
