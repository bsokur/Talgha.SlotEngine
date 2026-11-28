using System.Globalization;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Gambles.Configuration;

/// <summary>Explicit source of the amount at risk. Fixed awards preserve the base spin payout separately.</summary>
public sealed class GambleFunding
{
    private GambleFunding(long? fixedAwardUnits) => FixedAwardUnits = fixedAwardUnits;

    public static GambleFunding SpinPayout { get; } = new(null);

    public static GambleFunding FixedAward(long amountUnits)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amountUnits);
        return new GambleFunding(amountUnits);
    }

    public long? FixedAwardUnits { get; }
    public bool IsAdditionalAward => FixedAwardUnits.HasValue;
    public string ConfigurationKey => FixedAwardUnits is long amount
        ? string.Create(CultureInfo.InvariantCulture, $"fixed-award-v1:amount={amount}")
        : "spin-payout-v1";

    public long GetAmount(SpinEvaluation spin)
    {
        ArgumentNullException.ThrowIfNull(spin);
        return FixedAwardUnits ?? spin.TotalPayoutUnits;
    }
}
