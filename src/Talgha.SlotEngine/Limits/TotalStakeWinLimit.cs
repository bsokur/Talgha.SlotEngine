using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Limits;

/// <summary>Explicit gross payout cap for one spin.</summary>
public sealed class TotalStakeWinLimit : IWinLimitPolicy, IGameRulesValidator
{
    public TotalStakeWinLimit(long multiplier)
    {
        if (multiplier <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(multiplier));
        }

        Multiplier = multiplier;
    }
    /// <summary>Positive factor that converts the total stake to a gross spin payout cap.</summary>
    public long Multiplier { get; }
    public string ConfigurationKey => $"total-stake-spin-limit-v1:{Multiplier}";
    /// <exception cref="OverflowException">The stake multiplied by the cap factor exceeds integer payout storage.</exception>
    public long? MaximumPayout(long calculationStake) => checked(calculationStake * Multiplier);
    public void Validate(GameDefinition game) => ValidateRules(game.ValidationContext);
    public void ValidateRules(GameValidationContext rules)
    {
        if ((System.Numerics.BigInteger)rules.Bets.AllowedTotalStakeUnits.Max() * Multiplier > long.MaxValue)
        {
            throw new ArgumentException("The spin limit exceeds payout storage.");
        }
    }
}
