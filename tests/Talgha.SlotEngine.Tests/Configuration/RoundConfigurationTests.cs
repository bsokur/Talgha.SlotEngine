using System.Text.Json;
using System.Text.Json.Nodes;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Configuration;

public sealed class RoundConfigurationTests
{
    [Theory]
    [InlineData("PaylineGame.json")]
    [InlineData("GinAndSunriseGame.json")]
    public void RoundOptInCompilesWithOrWithoutGamble(string sample)
    {
        var package = JsonNode.Parse(ReadSampleJson(sample))!;
        package["round"] = new JsonObject { ["rulesVersion"] = RoundRules.CurrentVersion };

        var game = GamePackageLoader.Load(package.ToJsonString());

        Assert.NotNull(game.RoundRules);
        Assert.Equal(RoundRules.CurrentVersion, game.RoundRules.Version);
        Assert.Equal(game.RoundRules.Version, game.RoundRules.ConfigurationKey);
        Assert.Equal(LoadSample(sample).GambleFeature?.ConfigurationKey, game.GambleFeature?.ConfigurationKey);
    }

    [Theory]
    [InlineData("unsupported")]
    [InlineData("")]
    [InlineData(" ")]
    public void UnsupportedRoundRulesAreRejectedBeforeSymbolMapping(string version)
    {
        var package = JsonNode.Parse(ReadSampleJson("PaylineGame.json"))!;
        package["round"] = new JsonObject { ["rulesVersion"] = version };
        package["symbols"]![0] = -1;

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

    [Theory]
    [InlineData("PaylineGame.json")]
    [InlineData("GinAndSunriseGame.json")]
    public void RoundRulesChangeIdentityAndSurviveBuilderCopy(string sample)
    {
        var original = new GameDefinitionBuilder(LoadSample(sample)) { RoundRules = null, GambleFeature = null }.Build();
        var roundGame = new GameDefinitionBuilder(original) { RoundRules = new RoundRules() }.Build();
        var copy = new GameDefinitionBuilder(roundGame).Build();
        var standalone = new GameDefinitionBuilder(roundGame) { RoundRules = null }.Build();

        Assert.Null(original.RoundRules);
        Assert.NotEqual(original.Fingerprint, roundGame.Fingerprint);
        Assert.Equal(roundGame.RoundRules, copy.RoundRules);
        Assert.Equal(roundGame.Fingerprint, copy.Fingerprint);
        Assert.Equal(original.Fingerprint, standalone.Fingerprint);
    }

    [Fact]
    public void PackageAndBuilderProduceTheSameRoundIdentity()
    {
        var package = JsonNode.Parse(ReadSampleJson("GinAndSunriseGame.json"))!;
        package["round"] = new JsonObject { ["rulesVersion"] = RoundRules.CurrentVersion };
        var compiled = GamePackageLoader.Load(package.ToJsonString());
        var built = new GameDefinitionBuilder(LoadSample("GinAndSunriseGame.json"))
        {
            RoundRules = new RoundRules()
        }.Build();

        Assert.Equal(built.Fingerprint, compiled.Fingerprint);
    }

    [Fact]
    public void ExplicitNullRoundAllowsStandaloneSpinsWithoutFeatures()
    {
        var package = JsonNode.Parse(ReadSampleJson("PaylineGame.json"))!;
        package["round"] = null;

        var game = GamePackageLoader.Load(package.ToJsonString());

        Assert.Null(game.RoundRules);
        Assert.Equal(LoadSample("PaylineGame.json").Fingerprint, game.Fingerprint);
    }
}
