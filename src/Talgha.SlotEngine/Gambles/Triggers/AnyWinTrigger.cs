using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Gambles.Triggers;

/// <summary>Matches any positive payable spin outcome, after the spin cap.</summary>
public sealed class AnyWinTrigger : IGambleTrigger
{
    public string ConfigurationKey => "any-win-v1";
    public void ValidateRules(GameDefinition game) => ArgumentNullException.ThrowIfNull(game);
    public bool Matches(SpinEvaluation spin)
    {
        ArgumentNullException.ThrowIfNull(spin);
        return spin.TotalPayoutUnits > 0;
    }
}
