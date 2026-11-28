using System.Collections.Frozen;
using System.Text.Json;
using Talgha.SlotEngine.Gambles.Modules;

namespace Talgha.SlotEngine.Gambles.Configuration;

/// <summary>Explicit immutable registration of trusted module factories; does not load assemblies or retain mutable global registrations.</summary>
public sealed class GambleModuleRegistry
{
    private readonly FrozenDictionary<(string Type, string Version), IGambleModuleFactory> _factories;

    public GambleModuleRegistry(IEnumerable<IGambleModuleFactory> factories)
    {
        ArgumentNullException.ThrowIfNull(factories);
        var captured = new Dictionary<(string, string), IGambleModuleFactory>();
        foreach (var factory in factories)
        {
            ArgumentNullException.ThrowIfNull(factory);
            var key = (IdentityText.Require(factory.Type, nameof(factory.Type)), IdentityText.Require(factory.RulesVersion, nameof(factory.RulesVersion)));
            if (!captured.TryAdd(key, factory))
            {
                throw new ArgumentException("A gamble module type and version can be registered only once.", nameof(factories));
            }
        }
        _factories = captured.ToFrozenDictionary();
    }

    public static GambleModuleRegistry Default { get; } = new([new HigherCardModuleFactory()]);

    public IGambleModule Compile(string type, string rulesVersion, JsonElement settings)
    {
        IdentityText.Require(type, nameof(type));
        IdentityText.Require(rulesVersion, nameof(rulesVersion));
        if (!_factories.TryGetValue((type, rulesVersion), out var factory))
        {
            throw new ArgumentException("The gamble module type and rules version are not registered.");
        }
        if (settings.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Gamble module settings must be an object.", nameof(settings));
        }
        var module = factory.Compile(settings) ?? throw new ArgumentException("The module factory returned no implementation.");
        if (module.Type != type || module.RulesVersion != rulesVersion)
        {
            throw new ArgumentException("The compiled gamble module does not match its registered identity.");
        }
        return module;
    }
}
