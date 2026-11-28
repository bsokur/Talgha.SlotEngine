using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Gambles.Triggers;

/// <summary>Deterministic, immutable eligibility condition evaluated on a completed spin.</summary>
public interface IGambleTrigger
{
    string ConfigurationKey { get; }
    void ValidateRules(GameDefinition game);
    bool Matches(SpinEvaluation spin);
}
