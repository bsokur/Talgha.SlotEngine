using System.Text.Json;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Gambles.Modules;

/// <summary>
/// A configured, deterministic gamble implementation. Implementations are trusted code and must remain
/// immutable and support concurrent calls. All outcome randomness must use the supplied draw source.
/// </summary>
public interface IGambleModule
{
    string Type { get; }
    string RulesVersion { get; }
    string ConfigurationKey { get; }
    long MaximumPayoutUnits { get; }
    bool CanOffer(long amount);
    void ValidateRules(GameDefinition game);
    JsonElement Start(GambleContext context, IRandomDrawSource draws);
    JsonElement Apply(GambleContext context, JsonElement state, JsonElement action, IRandomDrawSource draws);
    GambleInspection Inspect(GambleContext context, JsonElement state);
}
