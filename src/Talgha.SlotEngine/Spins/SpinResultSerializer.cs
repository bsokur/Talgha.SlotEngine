using System.Text.Json.Serialization;
using System.Text.Json;
using Talgha.SlotEngine.Spins.Validation;

namespace Talgha.SlotEngine.Spins;

/// <summary>Strict JSON for completed v1 outcomes. Reading an archive does not verify it against game math or authorize settlement.</summary>
public static class SpinResultSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 32
    };

    public static string Serialize(SpinEvaluation result)
    {
        ArgumentNullException.ThrowIfNull(result);
        Validate(result);
        return JsonSerializer.Serialize(result, Options);
    }

    /// <summary>Reads a v1 result from input limited to two million characters.</summary>
    public static SpinEvaluation Deserialize(string json) => Deserialize(json, 2_000_000);

    /// <summary>Reads a v1 result with a caller-specified maximum number of input characters.</summary>
    public static SpinEvaluation Deserialize(string json, int maxCharacters)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCharacters);
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        if (json.Length > maxCharacters)
        {
            throw new JsonException("Spin result exceeds the size limit.");
        }
        return ReadResult(json);
    }

    /// <summary>Reads an archive of any size produced by <see cref="Serialize"/> from trusted storage.</summary>
    public static SpinEvaluation DeserializeTrusted(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return ReadResult(json);
    }

    private static SpinEvaluation ReadResult(string json)
    {
        try
        {
            var result = JsonSerializer.Deserialize<SpinEvaluation>(json, Options)
                ?? throw new JsonException("A completed spin result is required.");
            Validate(result);
            return result;
        }
        catch (ArgumentException error)
        {
            // Domain constructors and value-type accessors reject invalid board data and coordinates.
            throw new JsonException("The archive contains invalid result data.", error);
        }
    }

    private static void Validate(SpinEvaluation result)
    {
        try
        {
            SpinResultValidator.Validate(result);
        }
        catch (SpinResultValidationException error)
        {
            throw new JsonException(error.Message, error.InnerException);
        }
    }
}
