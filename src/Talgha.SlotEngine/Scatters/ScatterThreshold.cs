using System.Text.Json.Serialization;

namespace Talgha.SlotEngine.Scatters;

/// <summary>Minimum qualifying count and gross award as a positive multiple of total stake.</summary>
public sealed record ScatterThreshold(
    [property: JsonRequired] int MinimumCount,
    [property: JsonRequired] long TotalStakeMultiplier);
