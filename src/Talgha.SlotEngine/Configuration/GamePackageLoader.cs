using System.Text.Json;
using System.Text.Json.Serialization;
using Talgha.SlotEngine.Configuration.Packages;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles.Configuration;

namespace Talgha.SlotEngine.Configuration;

/// <summary>Strict data-only JSON loader for the built-in slot-engine-v1 component profile.</summary>
public static class GamePackageLoader
{
    public const int SchemaVersion = 1;
    public const int ModularSchemaVersion = 2;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        MaxDepth = 32
    };

    /// <summary>Parses strict camel-case JSON, rejects unknown or duplicate fields, and compiles validated immutable game rules. Input is limited to 2,000,000 characters.</summary>
    public static GameDefinition Load(string json) => Load(json, GambleModuleRegistry.Default);

    public static GameDefinition Load(string json, GambleModuleRegistry modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        if (json.Length > 2_000_000)
        {
            throw new ArgumentException("Game package exceeds the loader size limit.");
        }

        var package = JsonSerializer.Deserialize<GamePackage>(json, Options) ?? throw new ArgumentException("Empty game package.");
        return Compile(package, modules);
    }

    /// <summary>Copies transport configuration into immutable domain data and validates the built-in component profile.</summary>
    public static GameDefinition Compile(GamePackage package) => Compile(package, GambleModuleRegistry.Default);

    public static GameDefinition Compile(GamePackage package, GambleModuleRegistry modules) => GamePackageCompiler.Compile(package, modules);

}
