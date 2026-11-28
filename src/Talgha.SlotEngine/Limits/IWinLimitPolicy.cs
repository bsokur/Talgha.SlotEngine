using Talgha.SlotEngine.Configuration;

namespace Talgha.SlotEngine.Limits;

/// <summary>Defines an optional gross payout cap for one complete spin.</summary>
public interface IWinLimitPolicy : IGameComponent
{
    /// <summary>Maximum gross spin payout, or null when the game has no payout cap.</summary>
    /// <param name="calculationStake">Total spin stake in integer accounting units.</param>
    /// <returns>A positive cap in integer currency units, or null for no gameplay cap.</returns>
    long? MaximumPayout(long calculationStake);
}
