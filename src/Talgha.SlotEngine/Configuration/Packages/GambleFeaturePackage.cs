using System.Text.Json;

namespace Talgha.SlotEngine.Configuration.Packages;

/// <summary>Schema 1 module selection with explicit trigger and amount source.</summary>
public sealed record GambleFeaturePackage(
    string Type,
    string RulesVersion,
    JsonElement Settings,
    GambleTriggerPackage Trigger,
    GambleFundingPackage Funding);
