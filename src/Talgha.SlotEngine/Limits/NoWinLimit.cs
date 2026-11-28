using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Limits;

/// <summary>No gameplay payout cap. Checked arithmetic still rejects storage overflow.</summary>
public sealed class NoWinLimit : IWinLimitPolicy, IGameRulesValidator
{
    public string ConfigurationKey => "no-win-limit-v1";
    public long? MaximumPayout(long calculationStake) => null;
    public void Validate(GameDefinition game) => ValidateRules(game.ValidationContext);
    public void ValidateRules(GameValidationContext rules)
    {
    }
}
