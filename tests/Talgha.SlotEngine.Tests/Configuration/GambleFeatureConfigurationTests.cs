using System.Text.Json;
using System.Text.Json.Nodes;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Gambles.Configuration;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Configuration;

public sealed class GambleFeatureConfigurationTests
{
    [Fact]
    public void Package_CompilesExplicitModuleTriggerAndFunding()
    {
        var game = GamePackageLoader.Load(Package().ToJsonString());

        Assert.Equal(RoundRules.CurrentVersion, game.RoundRules!.Version);
        Assert.Equal("higher-card", game.GambleFeature!.Module.Type);
        Assert.Equal("higher-card-v1", game.GambleFeature.Module.RulesVersion);
        Assert.Equal(10_000, game.GambleFeature.Module.MaximumPayoutUnits);
        Assert.False(game.GambleFeature.Funding.IsAdditionalAward);
        Assert.Equal(game.Fingerprint, new GameDefinitionBuilder(game).Build().Fingerprint);
    }

    [Theory]
    [InlineData("module")]
    [InlineData("module-payout")]
    [InlineData("disabled")]
    [InlineData("trigger")]
    [InlineData("funding")]
    public void EveryBehaviorSetting_ContributesToTheFingerprint(string change)
    {
        var original = Package();
        var changed = Package();
        switch (change)
        {
            case "module":
                changed["gambleFeature"]!["settings"]!["maximumAttempts"] = 2;
                break;
            case "module-payout":
                changed["gambleFeature"]!["settings"]!["maximumPayoutUnits"] = 900;
                break;
            case "disabled":
                changed.Remove("gambleFeature");
                break;
            case "trigger":
                changed["gambleFeature"]!["trigger"] = new JsonObject { ["type"] = "scatter-count", ["symbol"] = 1, ["minimumCount"] = 3 };
                break;
            case "funding":
                changed["gambleFeature"]!["funding"] = new JsonObject { ["type"] = "fixed-award", ["amountUnits"] = 100 };
                break;
        }

        Assert.NotEqual(GamePackageLoader.Load(original.ToJsonString()).Fingerprint, GamePackageLoader.Load(changed.ToJsonString()).Fingerprint);
    }

    [Theory]
    [InlineData("unsupported-schema")]
    [InlineData("legacy-round")]
    [InlineData("legacy-gamble")]
    [InlineData("missing-round")]
    [InlineData("unknown-module")]
    [InlineData("unknown-version")]
    [InlineData("invalid-symbol")]
    [InlineData("invalid-count")]
    [InlineData("irrelevant-trigger-field")]
    [InlineData("irrelevant-funding-field")]
    [InlineData("ineligible-fixed-award")]
    public void InvalidCompositionOrSettings_AreRejectedBeforeGameplay(string error)
    {
        var package = Package();
        var feature = package["gambleFeature"]!;
        switch (error)
        {
            case "unsupported-schema": package["schemaVersion"] = 2; break;
            case "legacy-round": package["round"]!["rulesVersion"] = "spin-gamble-round-v1"; break;
            case "legacy-gamble":
                package["gamble"] = new JsonObject { ["rulesVersion"] = "higher-card-v1", ["maximumAttempts"] = 5, ["maximumPayoutUnits"] = 10_000 };
                break;
            case "missing-round": package.Remove("round"); break;
            case "unknown-module": feature["type"] = "not-registered"; break;
            case "unknown-version": feature["rulesVersion"] = "future"; break;
            case "invalid-symbol":
                feature["trigger"] = new JsonObject { ["type"] = "scatter-count", ["symbol"] = 9999, ["minimumCount"] = 3 };
                break;
            case "invalid-count":
                feature["trigger"] = new JsonObject { ["type"] = "scatter-count", ["symbol"] = 1, ["minimumCount"] = 9999 };
                break;
            case "irrelevant-trigger-field": feature["trigger"]!["symbol"] = 1; break;
            case "irrelevant-funding-field": feature["funding"]!["amountUnits"] = 1; break;
            case "ineligible-fixed-award":
                feature["funding"] = new JsonObject { ["type"] = "fixed-award", ["amountUnits"] = 6000 };
                break;
        }

        if (error == "legacy-gamble")
        {
            Assert.Throws<JsonException>(() => GamePackageLoader.Load(package.ToJsonString()));
        }
        else
        {
            Assert.ThrowsAny<ArgumentException>(() => GamePackageLoader.Load(package.ToJsonString()));
        }
    }

    [Fact]
    public void AdditionalAward_RejectsPotentialCombinedPayoutOverflow()
    {
        var package = Package();
        package["gambleFeature"]!["settings"]!["maximumPayoutUnits"] = long.MaxValue;
        package["gambleFeature"]!["funding"] = new JsonObject { ["type"] = "fixed-award", ["amountUnits"] = 100 };

        Assert.Throws<ArgumentException>(() => GamePackageLoader.Load(package.ToJsonString()));
    }

    [Fact]
    public void ModuleSettings_UseTheirRegisteredStrictCodec()
    {
        var package = Package();
        package["gambleFeature"]!["settings"]!["unknown"] = true;

        Assert.Throws<JsonException>(() => GamePackageLoader.Load(package.ToJsonString()));
    }

    [Fact]
    public void Registry_RejectsDuplicateRegistrationsAndUnknownImplementations()
    {
        Assert.Throws<ArgumentException>(() => new GambleModuleRegistry([new HigherCardModuleFactory(), new HigherCardModuleFactory()]));
        Assert.Throws<ArgumentException>(() => GamePackageLoader.Load(Package().ToJsonString(), new GambleModuleRegistry([])));
    }

    private static JsonObject Package()
    {
        var package = JsonNode.Parse(ReadSampleJson("PaylineGame.json"))!.AsObject();
        package["schemaVersion"] = 1;
        package["round"] = new JsonObject { ["rulesVersion"] = RoundRules.CurrentVersion };
        package["gambleFeature"] = new JsonObject
        {
            ["type"] = "higher-card",
            ["rulesVersion"] = "higher-card-v1",
            ["settings"] = new JsonObject { ["maximumAttempts"] = 5, ["maximumPayoutUnits"] = 10_000 },
            ["trigger"] = new JsonObject { ["type"] = "any-win" },
            ["funding"] = new JsonObject { ["type"] = "spin-payout" }
        };
        return package;
    }
}
