using System.Text.Json;

namespace Talgha.SlotEngine.Gambles.Modules;

/// <summary>Explicit registration linking one module type and rules version to its strict settings compiler.</summary>
public interface IGambleModuleFactory
{
    string Type { get; }
    string RulesVersion { get; }
    IGambleModule Compile(JsonElement settings);
}
