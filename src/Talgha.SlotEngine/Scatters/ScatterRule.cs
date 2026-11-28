using System.Collections.Immutable;
using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Scatters;

/// <summary>Cash thresholds for one scatter symbol, independently counted on the original stopped board.</summary>
public sealed class ScatterRule
{
    public ScatterRule(SymbolId symbol, IEnumerable<ScatterThreshold> thresholds, bool atMostOnePerReel = true)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        Symbol = symbol;
        AtMostOnePerReel = atMostOnePerReel;
        var captured = thresholds.ToImmutableArray();
        if (captured.IsEmpty || captured.Any(entry => entry is null || entry.MinimumCount <= 0 || entry.TotalStakeMultiplier <= 0)
            || captured.Select(entry => entry.MinimumCount).Distinct().Count() != captured.Length)
        {
            throw new ArgumentException("Scatter thresholds need unique positive counts and payouts.", nameof(thresholds));
        }

        Thresholds = captured.OrderBy(entry => entry.MinimumCount).ToImmutableArray();
        for (int index = 1; index < Thresholds.Length; index++)
        {
            if (Thresholds[index].TotalStakeMultiplier < Thresholds[index - 1].TotalStakeMultiplier)
            {
                throw new ArgumentException("Scatter payouts must not decrease at higher counts.", nameof(thresholds));
            }
        }
    }

    public SymbolId Symbol { get; }
    public ImmutableArray<ScatterThreshold> Thresholds { get; }
    public bool AtMostOnePerReel { get; }
}
