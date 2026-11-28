using System.Globalization;

namespace Talgha.SlotEngine.Gambles;

/// <summary>Limits for the fixed higher-card rules. A deal consumes an attempt, including a tie.</summary>
public sealed record GambleRules
{
    public GambleRules(int maximumAttempts, long maximumPayoutUnits)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumAttempts);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumPayoutUnits, 2);
        MaximumAttempts = maximumAttempts;
        MaximumPayoutUnits = maximumPayoutUnits;
    }

    public int MaximumAttempts { get; }
    public long MaximumPayoutUnits { get; }
    public string Version => HigherCardGamble.RulesVersion;

    /// <summary>Identifies the deck, dealing, commitment, tie, payout, and configured limit rules.</summary>
    public string ConfigurationKey => string.Create(
        CultureInfo.InvariantCulture,
        $"{Version}:attempts={MaximumAttempts}:maximum={MaximumPayoutUnits}");
}
