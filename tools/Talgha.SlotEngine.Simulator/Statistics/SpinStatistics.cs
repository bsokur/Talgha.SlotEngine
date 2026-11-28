using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Simulator.Statistics;

internal sealed class SpinStatistics
{
    internal long Observations
    {
        get; private set;
    }
    internal long Hits
    {
        get; private set;
    }
    internal long ExpansionSpins
    {
        get; private set;
    }
    internal long ExpandedReels
    {
        get; private set;
    }
    internal long CapHits
    {
        get; private set;
    }
    internal long LargestPayout
    {
        get; private set;
    }
    internal decimal TotalStake
    {
        get; private set;
    }
    internal decimal TotalPayout
    {
        get; private set;
    }
    internal decimal LinePayout
    {
        get; private set;
    }
    internal decimal CapAdjustment
    {
        get; private set;
    }
    internal double Mean
    {
        get; private set;
    }
    internal double M2
    {
        get; private set;
    }
    internal double SampleVariance => Observations > 1 ? M2 / (Observations - 1) : 0;
    internal decimal RtpPercent => TotalStake > 0 ? 100m * TotalPayout / TotalStake : 0;
    internal decimal HitPercent => Observations > 0 ? 100m * Hits / Observations : 0;
    internal decimal ExpansionPercent => Observations > 0 ? 100m * ExpansionSpins / Observations : 0;
    internal SortedDictionary<int, decimal> ScatterPayout { get; } = [];
    internal SortedDictionary<int, long> ScatterHits { get; } = [];
    internal SortedDictionary<long, long> Distribution { get; } = [];
    internal long[] Bands { get; } = new long[6];

    internal void Observe(SpinEvaluation result)
    {
        Observations++;
        TotalStake += result.StakeUnits;
        TotalPayout += result.TotalPayoutUnits;
        LinePayout += result.LineAwards.Sum(award => (decimal)award.BasePayoutUnits);
        CapAdjustment += result.CapAdjustmentUnits;
        if (result.TotalPayoutUnits > 0)
        {
            Hits++;
        }

        if (result.CapAdjustmentUnits > 0)
        {
            CapHits++;
        }

        if (result.ExpandedReels.Length > 0)
        {
            ExpansionSpins++;
        }

        ExpandedReels += result.ExpandedReels.Length;
        LargestPayout = Math.Max(LargestPayout, result.TotalPayoutUnits);
        foreach (var scatter in result.ScatterAwards)
        {
            int symbol = scatter.Symbol.Value;
            ScatterPayout[symbol] = ScatterPayout.GetValueOrDefault(symbol) + scatter.BasePayoutUnits;
            if (scatter.BasePayoutUnits > 0)
            {
                ScatterHits[symbol] = ScatterHits.GetValueOrDefault(symbol) + 1;
            }
        }
        Distribution[result.TotalPayoutUnits] = Distribution.GetValueOrDefault(result.TotalPayoutUnits) + 1;
        decimal multiple = (decimal)result.TotalPayoutUnits / result.StakeUnits;
        double value = (double)multiple;
        double delta = value - Mean;
        Mean += delta / Observations;
        M2 += delta * (value - Mean);
        int band = multiple == 0 ? 0 : multiple < 1 ? 1 : multiple < 2 ? 2 : multiple < 10 ? 3 : multiple < 100 ? 4 : 5;
        Bands[band]++;
    }
}
