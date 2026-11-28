using System.Text.Json;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Gambles.Triggers;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Gambles.Configuration;

/// <summary>One configured gamble with separate trigger and funding rules. Supplied implementations are trusted immutable code.</summary>
public sealed class GambleFeature
{
    public GambleFeature(IGambleModule module, IGambleTrigger trigger, GambleFunding funding)
    {
        Module = module ?? throw new ArgumentNullException(nameof(module));
        Trigger = trigger ?? throw new ArgumentNullException(nameof(trigger));
        Funding = funding ?? throw new ArgumentNullException(nameof(funding));
        ConfigurationKey = JsonSerializer.Serialize(new[]
        {
            "gamble-feature-v2",
            IdentityText.Require(module.Type, nameof(module.Type)),
            IdentityText.Require(module.RulesVersion, nameof(module.RulesVersion)),
            IdentityText.Require(module.ConfigurationKey, nameof(module.ConfigurationKey)),
            IdentityText.Require(trigger.ConfigurationKey, nameof(trigger.ConfigurationKey)),
            funding.ConfigurationKey
        });
    }

    public IGambleModule Module { get; }
    public IGambleTrigger Trigger { get; }
    public GambleFunding Funding { get; }
    public string ConfigurationKey { get; }

    /// <summary>Zero means no offer. A matching trigger alone never invents an amount to gamble.</summary>
    public long GetOfferedAmount(SpinEvaluation spin)
    {
        ArgumentNullException.ThrowIfNull(spin);
        if (!Trigger.Matches(spin))
        {
            return 0;
        }
        long amount = Funding.GetAmount(spin);
        return amount > 0 && amount <= Module.MaximumPayoutUnits && Module.CanOffer(amount) ? amount : 0;
    }

    internal void ValidateRules(GameDefinition game)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Module.MaximumPayoutUnits);
        Trigger.ValidateRules(game);
        Module.ValidateRules(game);
        if (Funding.FixedAwardUnits is long amount
            && (amount > Module.MaximumPayoutUnits || !Module.CanOffer(amount)))
        {
            throw new ArgumentException("The fixed award must be eligible under the configured gamble module.");
        }
    }
}
