namespace Talgha.SlotEngine.Definitions;

internal readonly record struct StakePayoutLimits(long MaximumOrdinaryAward, long MaximumScatterAward, long? SpinCap);
