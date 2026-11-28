using System.Text.Json;

namespace Talgha.SlotEngine.Gambles.Modules;

/// <summary>Strict settings compiler for the built-in higher-card module.</summary>
public sealed class HigherCardModuleFactory : IGambleModuleFactory
{
    public string Type => "higher-card";
    public string RulesVersion => HigherCardGamble.RulesVersion;

    public IGambleModule Compile(JsonElement settings)
    {
        var value = GambleJson.Deserialize<Settings>(settings);
        return new HigherCardModule(new GambleRules(value.MaximumAttempts, value.MaximumPayoutUnits));
    }

    private sealed record Settings(int MaximumAttempts, long MaximumPayoutUnits);
}
