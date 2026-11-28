using System.Text.Json.Nodes;
using Talgha.SlotEngine.Configuration;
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
    public void HigherCardModule_ResolvesOutcomesAndHidesChoices(int dealer, int player, long payout)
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
        ISlotEngine engine = new SlotEngine();
        var start = new RoundAction.Start("card-equivalence", 100);
        var modularStart = engine.Apply(modular, null, start, new Tape(0, 0, 0));
        Assert.Equal(["deal", "collect"], modularStart.View.Feature!.AllowedActions);

        var modularDeal = engine.Apply(
            modular,
            modularStart.State,
            RoundAction.PlayGamble.From(new HigherCardAction("deal")),
            new Tape(dealer, player, 0, 0, 0));
        var awaitingView = GambleJson.Deserialize<HigherCardView>(modularDeal.View.Feature!.Data);
        Assert.NotNull(awaitingView.Dealer);
        Assert.Equal(5, modularDeal.Draws.Length);
        Assert.Empty(awaitingView.RevealedChoices);
        Assert.Equal(["pick"], modularDeal.View.Feature.AllowedActions);
        Assert.Throws<InvalidOperationException>(() => engine.Apply(
            modular,
            modularDeal.State,
            RoundAction.PlayGamble.From(new HigherCardAction("collect")),
            new Tape()));

        var restored = RoundStateSerializer.Deserialize(modular, RoundStateSerializer.Serialize(modular, modularDeal.State));
        var modularPick = engine.Apply(modular, restored, RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), new Tape());
        var finalView = GambleJson.Deserialize<HigherCardView>(modularPick.View.Feature!.Data);

        Assert.Equal(payout, modularPick.State.FinalPayoutUnits);
        Assert.Equal(4, finalView.RevealedChoices.Length);
        Assert.Equal(0, finalView.SelectedCardIndex);
        Assert.Empty(modularPick.Draws);
        Assert.Empty(modularPick.View.Feature.AllowedActions);
    }
}
