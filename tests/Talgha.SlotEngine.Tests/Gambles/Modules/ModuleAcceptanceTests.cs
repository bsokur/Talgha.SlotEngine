using System.Collections.Immutable;
using System.Text.Json;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Gambles.Configuration;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Gambles.Modules;

/// <summary>Shared acceptance scenarios for the built-in module and an independently implemented module.</summary>
public sealed class ModuleAcceptanceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SharedModule_IsDeterministicConcurrentReplayableAndDoesNotMutateInputs(bool higherCard)
    {
        var game = Game(higherCard);
        var engine = new SlotEngine();
        var expected = Play(game, engine, higherCard);
        var runs = await Task.WhenAll(Enumerable.Range(0, 32).Select(_ => Task.Run(() => Play(game, engine, higherCard))));

        Assert.All(runs, actual => Assert.Equal(expected, actual));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MalformedPrivateState_IsRejectedBeforeAllocatingMoreRandomness(bool higherCard)
    {
        var game = Game(higherCard);
        var engine = new SlotEngine();
        var started = engine.Apply(game, null, new RoundAction.Start("malformed-module", 100), new Tape(0, 0, 0, 1));
        var invalid = started.State with { Feature = started.State.Feature! with { Data = JsonSerializer.SerializeToElement(new { unexpected = true }) } };
        var draws = new Tape();

        Assert.Throws<JsonException>(() => engine.Apply(game, invalid, Action(higherCard, "collect"), draws));
        Assert.Equal(0, draws.Used);
    }

    private static string Play(GameDefinition game, SlotEngine engine, bool higherCard)
    {
        var actions = new List<RoundReplayStep>();
        var start = new RoundAction.Start("module-acceptance", 100);
        var startRecording = new RecordingDrawSource(new Tape(0, 0, 0, 1));
        var transition = engine.Apply(game, null, start, startRecording);
        actions.Add(new(start, startRecording.Snapshot()));
        if (higherCard)
        {
            var deal = Action(true, "deal");
            string before = RoundStateSerializer.Serialize(game, transition.State);
            var dealRecording = new RecordingDrawSource(new Tape(0, 0, 0, 0, 0));
            var next = engine.Apply(game, transition.State, deal, dealRecording);
            Assert.Equal(before, RoundStateSerializer.Serialize(game, transition.State));
            transition = next;
            actions.Add(new(deal, dealRecording.Snapshot()));
            var view = GambleJson.Deserialize<HigherCardView>(transition.View.Feature!.Data);
            Assert.Empty(view.RevealedChoices);
            Assert.Null(view.SelectedCardIndex);
            Assert.Equal(5, dealRecording.Snapshot().Length);
        }
        else
        {
            var view = GambleJson.Deserialize<ExternalChoiceModule.PublicView>(transition.View.Feature!.Data);
            Assert.Null(view.RevealedTarget);
            Assert.Null(view.Selected);
        }

        string awaiting = RoundStateSerializer.Serialize(game, transition.State);
        var restored = RoundStateSerializer.Deserialize(game, awaiting);
        var choice = Action(higherCard, "pick");
        var choiceRecording = new RecordingDrawSource(new Tape());
        var completed = engine.Apply(game, restored, choice, choiceRecording);
        actions.Add(new(choice, choiceRecording.Snapshot()));
        Assert.Equal(awaiting, RoundStateSerializer.Serialize(game, restored));
        Assert.Equal(RoundPhase.Completed, completed.State.Phase);
        Assert.Equal(400, completed.State.FinalPayoutUnits);
        Assert.InRange(completed.State.Feature!.AmountUnits, 0, game.GambleFeature!.Module.MaximumPayoutUnits);
        Assert.Empty(choiceRecording.Snapshot());
        Assert.Empty(completed.View.Feature!.AllowedActions);
        Assert.Throws<InvalidOperationException>(() => engine.Apply(game, completed.State, choice, new Tape()));
        string result = RoundStateSerializer.Serialize(game, completed.State);
        var restoredActions = JsonSerializer.Deserialize<RoundReplayStep[]>(JsonSerializer.Serialize(actions))!;
        Assert.Equal(result, RoundStateSerializer.Serialize(game, RoundReplay.Replay(game, restoredActions)));
        return result + JsonSerializer.Serialize(actions.Select(step => step.Draws).ToImmutableArray());
    }

    private static RoundAction Action(bool higherCard, string kind) => higherCard
        ? RoundAction.PlayGamble.From(new HigherCardAction(kind, kind == "pick" ? 0 : null))
        : RoundAction.PlayGamble.From(new ExternalChoiceModule.Choice(1));

    private static GameDefinition Game(bool higherCard)
    {
        var game = ModularFixtures.Game();
        var feature = game.GambleFeature!;
        return higherCard ? new GameDefinitionBuilder(game)
        {
            GambleFeature = new GambleFeature(new HigherCardModule(new GambleRules(1, 1000)), feature.Trigger, feature.Funding)
        }.Build() : game;
    }
}
