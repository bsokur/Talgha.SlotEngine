using System.Text.Json.Nodes;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles.Configuration;
using Talgha.SlotEngine.Gambles.Modules;

namespace Talgha.SlotEngine.Tests.Gambles.Modules;

internal static class ModularFixtures
{
    internal static GameDefinition Game(bool scatterTrigger = false, long? fixedAward = null)
    {
        var package = Package();
        if (scatterTrigger)
        {
            package["gambleFeature"]!["trigger"] = new JsonObject
            {
                ["type"] = "scatter-count",
                ["symbol"] = 8,
                ["minimumCount"] = 3
            };
        }
        if (fixedAward is long amount)
        {
            package["gambleFeature"]!["funding"] = new JsonObject
            {
                ["type"] = "fixed-award",
                ["amountUnits"] = amount
            };
        }
        return GamePackageLoader.Load(package.ToJsonString(), Registry());
    }

    internal static GambleModuleRegistry Registry() => new([new ExternalChoiceModule.Factory(), new HigherCardModuleFactory()]);

    internal static JsonNode Package() => JsonNode.Parse("""
        {
          "schemaVersion": 1,
          "profile": "slot-engine-v1",
          "gameId": "external-gamble-test",
          "mathVersion": "test-1",
          "visibleRows": 1,
          "symbols": [1, 2, 8],
          "reels": [[1, 2, 8], [1, 2, 8], [1, 2, 8]],
          "paylines": [{"id": 0, "rows": [0, 0, 0]}],
          "paytable": [{"symbol": 1, "matchCount": 3, "multiplier": 2}],
          "allowedStakes": [100],
          "round": {"rulesVersion": "modular-gamble-round-v2"},
          "gambleFeature": {
            "type": "test-choice",
            "rulesVersion": "test-choice-v1",
            "settings": {"maximumPayoutUnits": 1000},
            "trigger": {"type": "any-win"},
            "funding": {"type": "spin-payout"}
          }
        }
        """)!;
}
