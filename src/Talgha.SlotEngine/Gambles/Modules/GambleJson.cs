using System.Text.Json;
using System.Text.Json.Serialization;

namespace Talgha.SlotEngine.Gambles.Modules;

/// <summary>Strict camel-case codecs for registered modules. No CLR type names or global subtype registration are used.</summary>
public static class GambleJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        MaxDepth = 32
    };

    public static JsonElement Serialize<T>(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return JsonSerializer.SerializeToElement(value, Options);
    }

    public static T Deserialize<T>(JsonElement value)
    {
        if (value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            throw new JsonException("Module data is required.");
        }
        return value.Deserialize<T>(Options) ?? throw new JsonException("Module data is required.");
    }
}
