using System.Text.Json;
using System.Text.Json.Nodes;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles.Configuration;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Gambles.Modules;

public sealed class ModularRoundTests
{
    private readonly ISlotEngine _engine = new SlotEngine();

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 400)]
    public void RegisteredExternalModule_ResolvesOneChoiceWithoutCardActions(int choice, long payout)
    {
        var game = ModularFixtures.Game();
        var started = _engine.Apply(game, null, new RoundAction.Start("external", 100), new Tape(0, 0, 0, 1));

        Assert.Equal(RoundPhase.GambleActive, started.State.Phase);
        Assert.Null(started.State.Gamble);
        Assert.Equal(200, started.State.PendingPayoutUnits);
        Assert.Equal(4, started.Draws.Length);
        Assert.Equal(["choose"], started.View.Feature!.AllowedActions);
        Assert.Null(GambleJson.Deserialize<ExternalChoiceModule.PublicView>(started.View.Feature.Data).RevealedTarget);

        var action = RoundAction.PlayGamble.From(new ExternalChoiceModule.Choice(choice));
        var result = _engine.Apply(game, started.State, action, new Tape());

        Assert.Equal(RoundPhase.Completed, result.State.Phase);
        Assert.Equal(2, result.State.Revision);
        Assert.Equal(1, result.State.Feature!.Steps);
        Assert.Equal(payout, result.State.FinalPayoutUnits);
        Assert.Empty(result.Draws);
        Assert.Empty(result.View.Feature!.AllowedActions);
        Assert.Equal(1, GambleJson.Deserialize<ExternalChoiceModule.PublicView>(result.View.Feature.Data).RevealedTarget);
        Assert.Throws<InvalidOperationException>(() => _engine.Apply(game, result.State, action, new Tape()));
    }

    [Fact]
    public void ExternalModule_StateAndActionsRestoreAndReplayWithoutCoreSubtypeRegistration()
    {
        var game = ModularFixtures.Game();
        var action = new RoundAction.Start("replay-external", 100);
        var start = _engine.Apply(game, null, action, new Tape(0, 0, 0, 1));
        var restored = RoundStateSerializer.Deserialize(game, RoundStateSerializer.Serialize(game, start.State));
        var choice = RoundAction.PlayGamble.From(new ExternalChoiceModule.Choice(1));
        var finish = _engine.Apply(game, restored, choice, new Tape());
        RoundReplayStep[] steps = [new(action, start.Draws), new(choice, finish.Draws)];
        var restoredSteps = JsonSerializer.Deserialize<RoundReplayStep[]>(JsonSerializer.Serialize(steps))!;

        var replayed = RoundReplay.Replay(game, restoredSteps);

        Assert.Equal(RoundStateSerializer.Serialize(game, finish.State), RoundStateSerializer.Serialize(game, replayed));
        Assert.Equal(400, replayed.FinalPayoutUnits);
    }

    [Fact]
    public void MissingRegistration_CannotLoadAnExternalImplementation()
    {
        var json = ModularFixtures.Package().ToJsonString();

        Assert.ThrowsAny<ArgumentException>(() => GamePackageLoader.Load(json));
        Assert.NotNull(GamePackageLoader.Load(json, ModularFixtures.Registry()).GambleFeature);
    }

    [Fact]
    public void InvalidModuleActionsAndLegacyCardActions_AreRejectedBeforeDrawing()
    {
        var game = ModularFixtures.Game();
        var start = _engine.Apply(game, null, new RoundAction.Start("invalid-action", 100), new Tape(0, 0, 0, 1));
        var draws = new Tape();
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(
            game,
            start.State,
            RoundAction.PlayGamble.From(new ExternalChoiceModule.Choice(2)),
            draws));
        foreach (string json in new[] { "{\"index\":1,\"extra\":true}", "{\"index\":1,\"index\":0}", "{}" })
        {
            var action = new RoundAction.PlayGamble(JsonSerializer.Deserialize<JsonElement>(json));
            Assert.Throws<JsonException>(() => _engine.Apply(game, start.State, action, draws));
        }
        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, start.State, new RoundAction.Pick(0), draws));
        Assert.Equal(0, draws.Used);
    }

    [Fact]
    public void RestoredEnvelope_MustMatchModuleFundingProgressAndPrivateState()
    {
        var game = ModularFixtures.Game();
        var state = _engine.Apply(game, null, new RoundAction.Start("invalid-state", 100), new Tape(0, 0, 0, 1)).State;
        var feature = state.Feature!;
        var invalidPayload = JsonNode.Parse(feature.Data.GetRawText())!;
        invalidPayload["gambleId"] = "another-gamble";
        RoundState[] invalid =
        [
            state with { Feature = feature with { ModuleKey = "another-module" } },
            state with { Feature = feature with { InitialAmountUnits = 100 } },
            state with { Feature = feature with { RetainedPayoutUnits = 200 } },
            state with { Feature = feature with { AmountUnits = 400 } },
            state with { Feature = feature with { AmountUnits = 2000 } },
            state with { Feature = feature with { IsCompleted = true } },
            state with { Feature = feature with { Steps = 1 } },
            state with { Feature = feature with { Data = JsonSerializer.SerializeToElement(invalidPayload) } },
            state with { Feature = null }
        ];
        foreach (var malformed in invalid)
        {
            Assert.ThrowsAny<ArgumentException>(() => _engine.ValidateState(game, malformed));
            Assert.Throws<JsonException>(() => RoundStateSerializer.Deserialize(game, JsonSerializer.Serialize(malformed)));
        }
    }

    [Theory]
    [InlineData("amount")]
    [InlineData("completion")]
    [InlineData("duplicate-actions")]
    [InlineData("view")]
    public void ModuleOutput_MustSatisfySharedRoundInvariants(string fault)
    {
        var valid = ModularFixtures.Game();
        var feature = valid.GambleFeature!;
        var game = new GameDefinitionBuilder(valid)
        {
            GambleFeature = new GambleFeature(new BrokenInspectionModule(feature.Module, fault), feature.Trigger, feature.Funding)
        }.Build();

        Assert.ThrowsAny<ArgumentException>(() => _engine.Apply(game, null, new RoundAction.Start("invalid-output", 100), new Tape(0, 0, 0, 1)));
    }

    private sealed class BrokenInspectionModule(IGambleModule inner, string fault) : IGambleModule
    {
        public string Type => inner.Type;
        public string RulesVersion => inner.RulesVersion;
        public string ConfigurationKey => inner.ConfigurationKey + ":broken:" + fault;
        public long MaximumPayoutUnits => inner.MaximumPayoutUnits;
        public bool CanOffer(long amount) => inner.CanOffer(amount);
        public void ValidateRules(GameDefinition game) => inner.ValidateRules(game);
        public JsonElement Start(GambleContext context, IRandomDrawSource draws) => inner.Start(context, draws);
        public JsonElement Apply(GambleContext context, JsonElement state, JsonElement action, IRandomDrawSource draws) =>
            inner.Apply(context, state, action, draws);

        public GambleInspection Inspect(GambleContext context, JsonElement state)
        {
            var result = inner.Inspect(context, state);
            return fault switch
            {
                "amount" => result with { AmountUnits = MaximumPayoutUnits + 1 },
                "completion" => result with { IsCompleted = true },
                "duplicate-actions" => result with { AllowedActions = ["choose", "choose"] },
                "view" => result with { View = GambleJson.Serialize(1) },
                _ => throw new InvalidOperationException("Unknown test fault.")
            };
        }
    }
}
