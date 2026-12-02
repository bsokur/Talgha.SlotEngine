using System.Text.Json;
using System.Text.Json.Nodes;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Configuration;

public sealed class RoundConfigurationTests
{
    [Fact]
    public void UnsupportedRoundRulesAreRejected()
    {
        var package = JsonNode.Parse(ReadSampleJson("PaylineGame.json"))!;
        package["round"] = new JsonObject { ["rulesVersion"] = "unsupported" };

        Assert.Throws<ArgumentException>("round.rulesVersion", () => GamePackageLoader.Load(package.ToJsonString()));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"rulesVersion\":null}")]
    [InlineData("{\"rulesVersion\":\"spin-gamble-round-v1\",\"unexpected\":true}")]
    [InlineData("{\"rulesVersion\":\"spin-gamble-round-v1\",\"rulesVersion\":\"spin-gamble-round-v1\"}")]
    public void MalformedRoundConfigurationIsRejected(string roundJson)
    {
        string json = ReadSampleJson("PaylineGame.json");
        string withRound = json.Insert(json.IndexOf('{') + 1, $"\"round\":{roundJson},");

        Assert.Throws<JsonException>(() => GamePackageLoader.Load(withRound));
    }

    [Fact]
    public void RoundRulesChangeIdentityAndSurviveBuilderCopy()
    {
        var original = LoadSample("PaylineGame.json");
        var roundGame = new GameDefinitionBuilder(original) { RoundRules = new RoundRules() }.Build();
        var copy = new GameDefinitionBuilder(roundGame).Build();
        var standalone = new GameDefinitionBuilder(roundGame) { RoundRules = null }.Build();

        Assert.Null(original.RoundRules);
        Assert.NotEqual(original.Fingerprint, roundGame.Fingerprint);
        Assert.Equal(roundGame.RoundRules, copy.RoundRules);
        Assert.Equal(roundGame.Fingerprint, copy.Fingerprint);
        Assert.Equal(original.Fingerprint, standalone.Fingerprint);
    }
}
