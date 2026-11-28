using System.Text.Json.Nodes;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Gambles.Modules;

public sealed class HigherCardModuleRoundTests
{
    [Theory]
    [InlineData(0, 0, 400)]
    [InlineData(0, 12, 200)]
    [InlineData(12, 0, 0)]
    public void ModularHigherCard_PreservesLegacyOutcomesDrawsAndHiddenInformation(int dealer, int player, long payout)
    {
        var package = ModularFixtures.Package();
        package["gambleFeature"]!["type"] = "higher-card";
        package["gambleFeature"]!["rulesVersion"] = "higher-card-v1";
        package["gambleFeature"]!["settings"] = new JsonObject
        {
            ["maximumAttempts"] = 1,
            ["maximumPayoutUnits"] = 1000
        };
        var modular = GamePackageLoader.Load(package.ToJsonString());
        var legacy = new GameDefinitionBuilder(modular)
        {
            RoundRules = new RoundRules(),
            GambleFeature = null,
            GambleRules = new GambleRules(1, 1000)
        }.Build();
        ISlotEngine engine = new SlotEngine();
        var start = new RoundAction.Start("card-equivalence", 100);
        var modularStart = engine.Apply(modular, null, start, new Tape(0, 0, 0));
        var legacyStart = engine.Apply(legacy, null, start, new Tape(0, 0, 0));
        Assert.Equal(modularStart.State.PendingPayoutUnits, legacyStart.State.PendingPayoutUnits);
        Assert.Equal(["deal", "collect"], modularStart.View.Feature!.AllowedActions);

        var modularDeal = engine.Apply(
            modular,
            modularStart.State,
            RoundAction.PlayGamble.From(new HigherCardAction("deal")),
            new Tape(dealer, player, 0, 0, 0));
        var legacyDeal = engine.Apply(legacy, legacyStart.State, new RoundAction.Deal(), new Tape(dealer, player, 0, 0, 0));
        var awaitingView = GambleJson.Deserialize<HigherCardView>(modularDeal.View.Feature!.Data);
        Assert.Equal(legacyDeal.Draws, modularDeal.Draws);
        Assert.Equal(legacyDeal.View.Gamble!.Dealer, awaitingView.Dealer);
        Assert.Empty(awaitingView.RevealedChoices);
        Assert.Equal(["pick"], modularDeal.View.Feature.AllowedActions);
        Assert.Throws<InvalidOperationException>(() => engine.Apply(
            modular,
            modularDeal.State,
            RoundAction.PlayGamble.From(new HigherCardAction("collect")),
            new Tape()));

        var restored = RoundStateSerializer.Deserialize(modular, RoundStateSerializer.Serialize(modular, modularDeal.State));
        var modularPick = engine.Apply(modular, restored, RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), new Tape());
        var legacyPick = engine.Apply(legacy, legacyDeal.State, new RoundAction.Pick(0), new Tape());
        var finalView = GambleJson.Deserialize<HigherCardView>(modularPick.View.Feature!.Data);

        Assert.Equal(payout, modularPick.State.FinalPayoutUnits);
        Assert.Equal(legacyPick.State.FinalPayoutUnits, modularPick.State.FinalPayoutUnits);
        Assert.Equal(legacyPick.View.Gamble!.LastOutcome, finalView.LastOutcome);
        Assert.Equal(legacyPick.View.Gamble.RevealedChoices, finalView.RevealedChoices);
        Assert.Empty(modularPick.Draws);
        Assert.Empty(modularPick.View.Feature.AllowedActions);
    }
}
