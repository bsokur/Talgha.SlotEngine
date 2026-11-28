using System.Text.Json.Nodes;
using System.Text.Json;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Spins;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Spins;

public sealed class ResultSerializationTests
{
    // Captured from the v1 writer for a fixed two-reel game with a line and an independent scatter.
    private const string V1Archive = """
        {
          "EvaluationId": "archived", "GameId": "fixed-archive", "MathVersion": "1",
          "GameFingerprint": "9E327D1F531B2A1B63DDB8D21EB3BF49635665AFD186C995654D2B6AED3BF5EA",
          "EngineVersion": "1.0.0", "RulesVersion": "slot-engine-v1",
          "StakeUnits": 100, "InitialStops": [0,0],
          "OriginalGrid": { "ReelCount": 2, "RowCount": 2, "Cells": [
            {"Id":0,"Symbol":{"Value":1}}, {"Id":1,"Symbol":{"Value":2}},
            {"Id":2,"Symbol":{"Value":1}}, {"Id":3,"Symbol":{"Value":2}} ] },
          "EvaluatedGrid": { "ReelCount": 2, "RowCount": 2, "Cells": [
            {"Id":0,"Symbol":{"Value":1}}, {"Id":1,"Symbol":{"Value":2}},
            {"Id":2,"Symbol":{"Value":1}}, {"Id":3,"Symbol":{"Value":2}} ] },
          "ExpandedReels": [],
          "LineAwards": [{"PaylineId":0,"Symbol":{"Value":1},"MatchCount":2,"PaytableMultiplier":6,"BasePayoutUnits":600,
            "Positions":[{"Reel":0,"Row":0},{"Reel":1,"Row":0}],"WildPositions":[]}],
          "ScatterAwards": [{"Symbol":{"Value":2},"Count":2,"BasePayoutUnits":100,
            "Positions":[{"Reel":0,"Row":1},{"Reel":1,"Row":1}]}],
          "RawPayoutUnits": 700, "TotalPayoutUnits": 700, "CapAdjustmentUnits": 0,
          "EngineBuildId": "c227a934-e0eb-4e00-b586-8e4de1cb3363"
        }
        """;

    [Fact]
    public void ContributingPositionsAreValidatedBeforeWildEvidence()
    {
        var result = SpinResultSerializer.Deserialize(V1Archive);
        var award = result.LineAwards[0] with
        {
            Positions = [new(0, 0), new(1, 99)],
            WildPositions = default
        };

        var error = Assert.Throws<JsonException>(() => SpinResultSerializer.Serialize(result with { LineAwards = [award] }));

        Assert.Contains("out-of-bounds position", error.Message);
    }

    [Fact]
    public void ScatterCountIsValidatedBeforeGridEvidence()
    {
        var result = SpinResultSerializer.Deserialize(V1Archive);
        var scatter = result.ScatterAwards[0] with { Count = 1, Positions = [new(0, 99), new(1, 99)] };

        var error = Assert.Throws<JsonException>(() => SpinResultSerializer.Serialize(result with { ScatterAwards = [scatter] }));

        Assert.Equal("Invalid scatter identity, count, payout, or positions.", error.Message);
    }

    [Fact]
    public void IdentityIsValidatedBeforeBoardStructureAndPayoutsOnReadAndWrite()
    {
        var result = SpinResultSerializer.Deserialize(V1Archive) with
        {
            RulesVersion = "unsupported",
            InitialStops = [],
            TotalPayoutUnits = -1
        };
        var archive = JsonNode.Parse(V1Archive)!;
        archive["RulesVersion"] = result.RulesVersion;
        archive["InitialStops"] = new JsonArray();
        archive["TotalPayoutUnits"] = result.TotalPayoutUnits;

        var writeError = Assert.Throws<JsonException>(() => SpinResultSerializer.Serialize(result));
        var readError = Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(archive.ToJsonString()));

        Assert.Equal("Result identity text is invalid or the rules version is unsupported.", writeError.Message);
        Assert.Equal(writeError.Message, readError.Message);
    }

    [Fact]
    public void InvalidAwardEvidenceRetainsItsCauseOnReadAndWrite()
    {
        var result = SpinResultSerializer.Deserialize(V1Archive);
        var malformed = result with { LineAwards = [result.LineAwards[0] with { Positions = [] }] };
        var archive = JsonNode.Parse(V1Archive)!;
        archive["LineAwards"]![0]!["Positions"] = new JsonArray();

        var writeError = Assert.Throws<JsonException>(() => SpinResultSerializer.Serialize(malformed));
        var readError = Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(archive.ToJsonString()));

        Assert.IsType<InvalidOperationException>(writeError.InnerException);
        Assert.IsType<InvalidOperationException>(readError.InnerException);
        Assert.Equal(writeError.InnerException.Message, writeError.Message);
        Assert.Equal(writeError.Message, readError.Message);
    }

    [Fact]
    public void Archive_PreservesFieldsAndRequiresBuildIdentity()
    {
        var archive = JsonNode.Parse(V1Archive)!.AsObject();
        var restored = SpinResultSerializer.Deserialize(V1Archive);

        Assert.Equal(700, restored.TotalPayoutUnits);
        Assert.True(JsonNode.DeepEquals(archive, JsonNode.Parse(SpinResultSerializer.Serialize(restored))));
        Assert.True(archive.Remove("EngineBuildId"));
        Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(archive.ToJsonString()));
        archive["EngineBuildId"] = null;
        Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(archive.ToJsonString()));
        archive["EngineBuildId"] = Guid.Empty;
        Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(archive.ToJsonString()));
    }

    [Fact]
    public void EvidenceComparison_IncludesNestedDataAndIdentity()
    {
        var result = SpinResultSerializer.Deserialize(V1Archive);
        var copy = SpinResultSerializer.Deserialize(V1Archive);
        Assert.True(result.HasSameEvidenceAs(copy));
        Assert.False(result.HasSameEvidenceAs(copy with { EvaluationId = "another-spin" }));
        var changedLine = copy.LineAwards[0] with { PaylineId = 1 };
        Assert.False(result.HasSameEvidenceAs(copy with { LineAwards = [changedLine] }));
    }

    [Theory]
    [InlineData("LineAwards", "BasePayoutUnits", "999")]
    [InlineData("LineAwards", "MatchCount", "-10")]
    [InlineData("LineAwards", "MatchCount", "1")]
    [InlineData("LineAwards", "Positions", """[{"Reel":0,"Row":0},{"Reel":1,"Row":900}]""")]
    [InlineData("LineAwards", "Positions", """[{"Row":0},{"Reel":1,"Row":0}]""")]
    [InlineData("LineAwards", "Positions", """[{"Reel":0},{"Reel":1,"Row":0}]""")]
    [InlineData("LineAwards", "Positions", """[{"Reel":0,"Row":0},{"Reel":0,"Row":0}]""")]
    [InlineData("LineAwards", "WildPositions", """[{"Reel":0,"Row":1}]""")]
    [InlineData("LineAwards", "Symbol", """{"Value":-7}""")]
    [InlineData("ScatterAwards", "Positions", """[{"Reel":0,"Row":0},{"Reel":1,"Row":1}]""")]
    [InlineData("ScatterAwards", "Positions", """[{"Reel":0,"Row":1},{"Reel":0,"Row":1}]""")]
    public void InvalidAwardEvidence_IsRejected(string awards, string property, string replacement)
    {
        var archive = JsonNode.Parse(V1Archive)!;
        archive[awards]![0]![property] = JsonNode.Parse(replacement);

        Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(archive.ToJsonString()));
    }

    [Theory]
    [InlineData("[]", 1, 1, 1, 2)]    // A symbol changed with no expanded reel.
    [InlineData("[0]", 1, 2, 1, 2)]   // A marked reel still contains different symbols.
    [InlineData("[0]", 3, 3, 1, 2)]   // The filled symbol was absent from the original reel.
    [InlineData("[0,1]", 1, 1, 2, 2)] // Marked reels were filled with different symbols.
    public void InvalidExpansionSymbols_AreRejected(string expandedReels, params int[] evaluatedSymbols)
    {
        var archive = JsonNode.Parse(V1Archive)!;
        archive["ExpandedReels"] = JsonNode.Parse(expandedReels);
        for (int i = 0; i < evaluatedSymbols.Length; i++)
        {
            archive["EvaluatedGrid"]!["Cells"]![i]!["Symbol"]!["Value"] = evaluatedSymbols[i];
        }

        Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(archive.ToJsonString()));
    }

    [Fact]
    public void Expansion_CannotChangeACellIdentity()
    {
        var archive = JsonNode.Parse(V1Archive)!;
        archive["ExpandedReels"] = JsonNode.Parse("[0]");
        var cells = archive["EvaluatedGrid"]!["Cells"]!;
        cells[1]!["Symbol"]!["Value"] = 1;
        cells[1]!["Id"] = 100;

        Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(archive.ToJsonString()));
    }

    [Fact]
    public void NonPaylineAwards_RetainEvaluatorDefinedMatchAndMultiplierSemantics()
    {
        var result = SpinResultSerializer.Deserialize(V1Archive);
        var custom = result.LineAwards[0] with { PaylineId = null, MatchCount = 1, PaytableMultiplier = 0 };
        var archived = result with { LineAwards = [custom] };

        Assert.True(archived.HasSameEvidenceAs(SpinResultSerializer.Deserialize(SpinResultSerializer.Serialize(archived))));
    }

    [Fact]
    public void TrustedArchive_RoundTripsEveryAwardAboveTheDefaultInputLimit()
    {
        const int reelCount = 13;
        const int lineCount = 1 << reelCount;
        var game = new GameDefinition(
            gameId: "large-archive",
            mathVersion: "1",
            visibleRows: 2,
            symbols: [A],
            reels: Enumerable.Repeat(new ReelStrip([A, A]), reelCount),
            paylines: Enumerable.Range(0, lineCount).Select(line =>
                new Payline(line, Enumerable.Range(0, reelCount).Select(reel => (line >> reel) & 1))),
            paytable: [new PaytableEntry(A, reelCount, 1)],
            bets: new BetDefinition([lineCount]));
        var result = new SlotEngine().Evaluate(game, new("large", lineCount), new Zeros());
        string json = SpinResultSerializer.Serialize(result);

        Assert.True(json.Length > 2_000_000);
        Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(json));
        Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(json, json.Length - 1));
        Assert.Equal(lineCount, SpinResultSerializer.Deserialize(json, json.Length).LineAwards.Length);
        Assert.True(result.HasSameEvidenceAs(SpinResultSerializer.DeserializeTrusted(json)));
    }

    [Theory]
    [InlineData("RulesVersion", "\"slot-engine-v2\"")]
    [InlineData("CapAdjustmentUnits", "1")]
    [InlineData("ExpandedReels", "[99]")]
    [InlineData("InitialStops", "[]")]
    public void InvalidArchivedOutcome_IsRejected(string property, string replacement)
    {
        var json = JsonNode.Parse(V1Archive)!;
        json[property] = JsonNode.Parse(replacement);

        Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(json.ToJsonString()));
    }

    [Fact]
    public void RemovedStateFieldsAndDuplicateFields_AreRejected()
    {
        var json = JsonNode.Parse(V1Archive)!;
        json["Continuation"] = new JsonObject();
        Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(json.ToJsonString()));

        string duplicate = V1Archive.Insert(V1Archive.Length - 1, ",\"StakeUnits\":100");
        Assert.Throws<JsonException>(() => SpinResultSerializer.Deserialize(duplicate));
    }
}
