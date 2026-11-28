using System.Security.Cryptography;
using System.Text.Json;
using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Configuration;

internal static class GameDefinitionFingerprint
{
    internal static string Compute(GameDefinition game)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            // These names and their order define the v1 hash format, independently of C# member names.
            writer.WriteStartObject();
            writer.WriteString("Format", "game-definition-v1");
            writer.WriteString("GameId", IdentityText.Require(game.GameId, nameof(game.GameId)));
            writer.WriteString("MathVersion", IdentityText.Require(game.MathVersion, nameof(game.MathVersion)));
            writer.WriteNumber("VisibleRows", game.VisibleRows);
            WriteProperty(writer, "Symbols", game.Symbols.Select(symbol => symbol.Value));
            WriteProperty(writer, "Reels", game.Reels.Select(reel => reel.Symbols.Select(symbol => symbol.Value)));
            WritePaylines(writer, game);
            WritePaytable(writer, game);
            WriteProperty(writer, "Stakes", game.Bets.AllowedTotalStakeUnits);
            var keys = game.Components.Select(component => IdentityText.Require(component.ConfigurationKey, nameof(component.ConfigurationKey)));
            WriteProperty(writer, "Components", keys);
            writer.WriteString("Rules", SlotEngine.RulesVersion);
            if (game.GambleRules is { } gamble)
            {
                writer.WriteString("Gamble", gamble.ConfigurationKey);
            }
            if (game.RoundRules is { } round)
            {
                writer.WriteString("Round", round.ConfigurationKey);
            }
            if (game.GambleFeature is { } feature)
            {
                writer.WriteString("GambleFeature", feature.ConfigurationKey);
            }
            writer.WriteEndObject();
        }
        return Convert.ToHexString(SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)));
    }

    private static void WritePaylines(Utf8JsonWriter writer, GameDefinition game)
    {
        writer.WriteStartArray("Lines");
        foreach (var line in game.Paylines)
        {
            writer.WriteStartObject();
            writer.WriteNumber("Id", line.Id);
            WriteProperty(writer, "Rows", line.Rows);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void WritePaytable(Utf8JsonWriter writer, GameDefinition game)
    {
        writer.WriteStartArray("Paytable");
        foreach (var award in game.Paytable)
        {
            writer.WriteStartObject();
            writer.WriteNumber("Symbol", award.Symbol.Value);
            writer.WriteNumber("MatchCount", award.MatchCount);
            writer.WriteNumber("Multiplier", award.Multiplier);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void WriteProperty<T>(Utf8JsonWriter writer, string name, T value)
    {
        writer.WritePropertyName(name);
        JsonSerializer.Serialize(writer, value);
    }
}
