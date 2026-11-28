using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Configuration.Packages;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Spins;
using Talgha.SlotEngine.Wilds;
using Talgha.SlotEngine.Wins;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Configuration;

public sealed class ConfigurationTests
{
    [Theory]
    [InlineData("schemaVersion", "3")]
    [InlineData("profile", "\"slot-engine-v2\"")]
    [InlineData("visibleRows", "3")]
    public void InvalidClassicConfiguration_IsRejected(string field, string value)
    {
        var package = JsonNode.Parse(ReadSampleJson("GinAndSunriseGame.json"))!;
        package[field] = JsonNode.Parse(value);

        Assert.ThrowsAny<ArgumentException>(() => GamePackageLoader.Load(package.ToJsonString()));
    }

    [Fact]
    public void GambleRulesAreCompiledBeforeDeferredSymbolMapping()
    {
        var package = JsonNode.Parse(ReadSampleJson("GinAndSunriseGame.json"))!;
        package["gambleFeature"]!["rulesVersion"] = "unsupported";
        package["symbols"]![0] = -1;

        var error = Assert.Throws<ArgumentException>(() => GamePackageLoader.Load(package.ToJsonString()));
        Assert.Contains("not registered", error.Message);
    }

    [Fact]
    public void ClassicLayoutRequiresAllFortyLinesEvenWhenTheStakeDividesEvenly()
    {
        var package = JsonNode.Parse(ReadSampleJson("GinAndSunriseGame.json"))!;
        package["paylines"]!.AsArray().RemoveAt(39);
        package["allowedStakes"] = new JsonArray(39);

        Assert.Throws<ArgumentException>("layout", () => GamePackageLoader.Load(package.ToJsonString()));
    }

    [Theory]
    [InlineData("reels")]
    [InlineData("paylines")]
    [InlineData("paytable")]
    [InlineData("scatters")]
    public void NullPackageEntriesRetainTheirArrayIndex(string collection)
    {
        var json = JsonNode.Parse(ReadSampleJson("GinAndSunriseGame.json"))!;
        json[collection]![1] = null;
        var package = json.Deserialize<GamePackage>(JsonSerializerOptions.Web)!;

        Assert.Throws<ArgumentException>($"{collection}[1]", () => GamePackageLoader.Compile(package));
    }

    [Fact]
    public void PolicyErrorsPrecedeDeferredReelConversion()
    {
        var json = JsonNode.Parse(ReadSampleJson("GinAndSunriseGame.json"))!;
        json["reels"]![0] = null;
        json["wilds"]!["symbols"] = null;
        var package = json.Deserialize<GamePackage>(JsonSerializerOptions.Web)!;

        Assert.Throws<ArgumentException>("wilds.symbols", () => GamePackageLoader.Compile(package));
    }

    [Fact]
    public void UnknownPackageField_IsRejected()
    {
        var package = JsonNode.Parse(ReadSampleJson("GinAndSunriseGame.json"))!;
        package["cascadePolicy"] = "obsolete";
        Assert.Throws<JsonException>(() => GamePackageLoader.Load(package.ToJsonString()));
    }

    [Fact]
    public void MissingAwardFields_AreRejected()
    {
        var package = JsonNode.Parse(ReadSampleJson("GinAndSunriseGame.json"))!;
        Assert.True(package["paytable"]![0]!.AsObject().Remove("matchCount"));

        Assert.Throws<JsonException>(() => GamePackageLoader.Load(package.ToJsonString()));
    }

    [Fact]
    public void DuplicatePackageField_IsRejected()
    {
        string json = ReadSampleJson("PaylineGame.json");
        string ambiguous = json.Insert(json.IndexOf('{') + 1, "\"schemaVersion\":1,");
        Assert.Throws<JsonException>(() => GamePackageLoader.Load(ambiguous));
    }

    [Theory]
    [InlineData("GinAndSunriseGame.json", "CD067BFBD76C9D2F54F33F1675DA399E6F070D751C96ADCF49511E8CAED3669D")]
    [InlineData("PaylineGame.json", "47F13D5294C99B7D17887427BF57C5792344B8B03A89B3360E7C388E5A445054")]
    public void ShippedDefinitions_HaveStableCurrentFingerprints(string sample, string expected) =>
        Assert.Equal(expected, LoadSample(sample).Fingerprint);

    [Fact]
    public void ChildPolicyKeys_WithEmbeddedSeparators_IdentifyDifferentGames()
    {
        var original = LoadSample("PaylineGame.json");
        GameDefinition WithPolicies(string substitutionKey, string selectionKey, bool pay) =>
            new GameDefinitionBuilder(original)
            {
                Policies = new GamePolicies
                {
                    Wins = new PaylineWinEvaluator(new KeyedSubstitution(substitutionKey), new KeyedSelection(selectionKey, pay))
                }
            }.Build();

        var paying = WithPolicies("sub-v1", "mode][select-v1", true);
        var declining = WithPolicies("sub-v1][mode", "select-v1", false);

        Assert.Equal("D25F010D48848BC8000C5DC97FE731A9AFC864B90F5581DE1D0E6E46E413B07C", paying.Fingerprint);
        Assert.Equal("B44EA62AE4E23F6F4C4A568E9B07C6CA4E180469184A1D503F51A0D4FA88C2C8", declining.Fingerprint);
        Assert.Equal(600, new SlotEngine().Evaluate(paying, new("probe", 100), new Zeros()).TotalPayoutUnits);
        Assert.Equal(0, new SlotEngine().Evaluate(declining, new("probe", 100), new Zeros()).TotalPayoutUnits);
        Assert.Equal("payline-candidates-v2:6:sub-v19:select-v1", WithPolicies("sub-v1", "select-v1", true).Wins.ConfigurationKey);
    }

    [Theory]
    [InlineData("", "selection-v1")]
    [InlineData("substitution-v1", " ")]
    public void PaylineEvaluator_RequiresBothChildKeys(string substitution, string selection) =>
        Assert.ThrowsAny<ArgumentException>(() => new PaylineWinEvaluator(new KeyedSubstitution(substitution), new KeyedSelection(selection, true)));

    [Fact]
    public void InvalidUnicodeCannotAliasTheReplacementCharacterInGameOrPolicyIdentity()
    {
        var game = Fixture();
        Assert.NotEmpty(new GameDefinitionBuilder(game) { GameId = "game-\uFFFD" }.Build().Fingerprint);
        Assert.Throws<ArgumentException>("GameId", () => new GameDefinitionBuilder(game) { GameId = "game-\uD800" }.Build());
        var invalidPolicy = new PaylineWinEvaluator(new KeyedSubstitution("sub-v1"), new KeyedSelection("select-\uD800", true));
        Assert.Throws<ArgumentException>("ConfigurationKey", () => new GameDefinitionBuilder(game)
        {
            Policies = new GamePolicies { Wins = invalidPolicy }
        }.Build());
    }

    [Fact]
    public void InvalidSpinIdentityIsRejectedBeforeDrawsAndAtTheArchiveBoundary()
    {
        const string malformed = "spin-\uD800";
        var game = Fixture();
        var draws = new Tape(0, 0, 0, 0, 0);
        var engine = new SlotEngine();
        Assert.Throws<ArgumentException>("EvaluationId", () => engine.Evaluate(game, new(malformed, 100), draws));
        Assert.Equal(0, draws.Used);

        var spin = engine.Evaluate(game, new("spin-\U0001F3B0", 100), draws);
        Assert.Equal(spin.EvaluationId, SpinResultSerializer.Deserialize(SpinResultSerializer.Serialize(spin)).EvaluationId);
        Assert.Throws<JsonException>(() => SpinResultSerializer.Serialize(spin with { EvaluationId = malformed }));
    }

    [Theory]
    [InlineData("symbols")]
    [InlineData("substitutesFor")]
    public void CompileAndLoad_RejectMissingWildArrays(string field)
    {
        var json = JsonNode.Parse(ReadSampleJson("GinAndSunriseGame.json"))!;
        json["wilds"]![field] = null;
        var package = json.Deserialize<GamePackage>(JsonSerializerOptions.Web)!;

        Assert.Throws<JsonException>(() => GamePackageLoader.Load(json.ToJsonString()));
        Assert.Throws<ArgumentException>($"wilds.{field}", () => GamePackageLoader.Compile(package));
    }

    [Fact]
    public void InvalidPaylineRows_ReportArrayIndexForNonconsecutiveIds()
    {
        var json = JsonNode.Parse(ReadSampleJson("PaylineGame.json"))!;
        json["paylines"]![0]!["id"] = 741;
        json["paylines"]![0]!["rows"]![0] = 20;

        Assert.Throws<ArgumentException>("paylines[0].rows", () => GamePackageLoader.Load(json.ToJsonString()));
    }

    [Fact]
    public void GambleOptIn_IsValidatedAndIncludedInPackageIdentity()
    {
        var package = JsonNode.Parse(ReadSampleJson("GinAndSunriseGame.json"))!.AsObject();
        var game = GamePackageLoader.Load(package.ToJsonString());
        Assert.Equal("higher-card-v1", game.GambleFeature!.Module.RulesVersion);
        Assert.Equal(game.Fingerprint, new GameDefinitionBuilder(game).Build().Fingerprint);
        var rules = package["gambleFeature"]!["settings"]!;
        rules["maximumAttempts"] = 4;
        Assert.NotEqual(game.Fingerprint, GamePackageLoader.Load(package.ToJsonString()).Fingerprint);
        rules["maximumAttempts"] = 5;
        rules["maximumPayoutUnits"] = 900;
        Assert.NotEqual(game.Fingerprint, GamePackageLoader.Load(package.ToJsonString()).Fingerprint);
        rules["maximumPayoutUnits"] = 1;
        Assert.ThrowsAny<ArgumentException>(() => GamePackageLoader.Load(package.ToJsonString()));
        rules["maximumPayoutUnits"] = 900;
        package["gambleFeature"]!["rulesVersion"] = "unknown";
        Assert.ThrowsAny<ArgumentException>(() => GamePackageLoader.Load(package.ToJsonString()));
        package.Remove("gambleFeature");
        var disabled = GamePackageLoader.Load(package.ToJsonString());
        Assert.Null(disabled.GambleFeature);
        Assert.NotEqual(game.Fingerprint, disabled.Fingerprint);
    }

    private sealed record KeyedSubstitution(string ConfigurationKey) : ISymbolSubstitutionPolicy
    {
        public ImmutableHashSet<SymbolId> InvolvedSymbols => [];
        public bool CanSubstitute(SymbolId actual, SymbolId target) => false;
        public void ValidateRules(GameValidationContext game) { }
    }

    private sealed record KeyedSelection(string ConfigurationKey, bool Pay) : IAwardSelectionPolicy
    {
        public WinAward? Select(ImmutableArray<WinAward> candidates) =>
            Pay && !candidates.IsEmpty ? candidates[0] : null;

        public void ValidateRules(GameValidationContext game) { }
    }
}
