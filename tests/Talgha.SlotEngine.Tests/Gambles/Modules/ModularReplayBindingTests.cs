using System.Text.Json;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles.Configuration;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Gambles.Triggers;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Gambles.Modules;

public sealed class ModularReplayBindingTests
{
    [Fact]
    public void Replay_RequiresExactlyTheExternalModuleDraws()
    {
        var game = ModularFixtures.Game();
        var engine = new SlotEngine();
        var action = new RoundAction.Start("strict-module-replay", 100);
        var started = engine.Apply(game, null, action, new Tape(0, 0, 0, 1));
        var moduleDraw = started.Draws[^1];
        Assert.Equal("test-choice-v1/target", moduleDraw.Request.Purpose);
        var wrongPurpose = moduleDraw with { Request = moduleDraw.Request with { Purpose = "another-rule" } };
        var extra = new RecordedDraw(new DrawRequest("unused", 0, "unused", 2), 1);

        Assert.Throws<InvalidOperationException>(() => RoundReplay.Replay(game, [new(action, started.Draws.RemoveAt(3))]));
        Assert.Throws<InvalidOperationException>(() => RoundReplay.Replay(game, [new(action, started.Draws.SetItem(3, wrongPurpose))]));
        Assert.Throws<InvalidOperationException>(() => RoundReplay.Replay(game, [new(action, started.Draws.Add(extra))]));
        Assert.ThrowsAny<ArgumentException>(() => RoundReplay.Replay(game, [new(action, started.Draws.Add(moduleDraw))]));

        var choice = RoundAction.PlayGamble.From(new ExternalChoiceModule.Choice(1));
        RoundReplayStep[] unexpectedResolutionDraw = [new(action, started.Draws), new(choice, [extra])];
        Assert.Throws<InvalidOperationException>(() => RoundReplay.Replay(game, unexpectedResolutionDraw));
    }

    [Theory]
    [InlineData("settings")]
    [InlineData("version")]
    [InlineData("trigger")]
    [InlineData("funding")]
    public void SavedRound_CannotResumeWithChangedModuleOrEntryRules(string change)
    {
        var game = ModularFixtures.Game();
        var engine = new SlotEngine();
        var state = engine.Apply(game, null, new RoundAction.Start("bound-rules", 100), new Tape(0, 0, 0, 1)).State;
        var original = game.GambleFeature!;
        var feature = change switch
        {
            "settings" => new GambleFeature(new ExternalChoiceModule(2000), original.Trigger, original.Funding),
            "version" => new GambleFeature(new VersionedChoiceModule(original.Module), original.Trigger, original.Funding),
            "trigger" => new GambleFeature(original.Module, new ScatterCountTrigger(A, 3), original.Funding),
            "funding" => new GambleFeature(original.Module, original.Trigger, GambleFunding.FixedAward(200)),
            _ => throw new InvalidOperationException("Unknown test variation.")
        };
        var changed = new GameDefinitionBuilder(game) { GambleFeature = feature }.Build();
        var draws = new Tape();

        Assert.NotEqual(game.Fingerprint, changed.Fingerprint);
        Assert.ThrowsAny<ArgumentException>(() => engine.Apply(
            changed,
            state,
            RoundAction.PlayGamble.From(new ExternalChoiceModule.Choice(1)),
            draws));
        Assert.Throws<JsonException>(() => RoundStateSerializer.Deserialize(changed, RoundStateSerializer.Serialize(game, state)));
        Assert.Equal(0, draws.Used);
    }

    [Fact]
    public void ModularProfileWithoutFeature_FinishesTheSpinDirectly()
    {
        var game = new GameDefinitionBuilder(ModularFixtures.Game()) { GambleFeature = null }.Build();
        var engine = new SlotEngine();
        var draws = new Tape(0, 0, 0);

        var result = engine.Apply(game, null, new RoundAction.Start("no-feature", 100), draws);

        Assert.Equal(RoundPhase.Completed, result.State.Phase);
        Assert.Equal(200, result.State.FinalPayoutUnits);
        Assert.Null(result.State.Feature);
        Assert.Null(result.View.Feature);
        Assert.Empty(result.View.AllowedActions);
        Assert.Equal(3, draws.Used);
        engine.ValidateState(game, RoundStateSerializer.Deserialize(game, RoundStateSerializer.Serialize(game, result.State)));
    }

    private sealed class VersionedChoiceModule(IGambleModule inner) : IGambleModule
    {
        public string Type => inner.Type;
        public string RulesVersion => "test-choice-v2";
        // Type and version participate independently in identity even if a module reuses a configuration key.
        public string ConfigurationKey => inner.ConfigurationKey;
        public long MaximumPayoutUnits => inner.MaximumPayoutUnits;
        public bool CanOffer(long amount) => inner.CanOffer(amount);
        public void ValidateRules(GameDefinition game) => inner.ValidateRules(game);
        public JsonElement Start(GambleContext context, IRandomDrawSource draws) => inner.Start(context, draws);
        public JsonElement Apply(GambleContext context, JsonElement state, JsonElement action, IRandomDrawSource draws) =>
            inner.Apply(context, state, action, draws);
        public GambleInspection Inspect(GambleContext context, JsonElement state) => inner.Inspect(context, state);
    }
}
