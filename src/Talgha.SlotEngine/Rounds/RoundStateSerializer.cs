using System.Text.Json;
using System.Text.Json.Serialization;
using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Rounds;

/// <summary>
/// Strict private snapshot format. Validates structure and exact release binding; does not prove authenticity,
/// verify historical math, or authorize payment. Store snapshots only in trusted storage.
/// </summary>
public static class RoundStateSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 32
    };

    public static string Serialize(GameDefinition game, RoundState state)
    {
        new RoundEngine().ValidateState(game, state);
        return JsonSerializer.Serialize(state, Options);
    }

    public static RoundState Deserialize(GameDefinition game, string json, int maxCharacters = 2_000_000)
    {
        RoundEngine.RequireRoundRules(game);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCharacters);
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        if (json.Length > maxCharacters)
        {
            throw new JsonException("Round state exceeds the size limit.");
        }
        try
        {
            var state = JsonSerializer.Deserialize<RoundState>(json, Options)
                ?? throw new JsonException("A round state is required.");
            new RoundEngine().ValidateState(game, state);
            return state;
        }
        catch (ArgumentException error)
        {
            throw new JsonException("The snapshot contains invalid round state.", error);
        }
    }
}
