using System.Text.Json;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Rounds;

public sealed class RoundRecordingTests
{
    [Fact]
    public void GinAndSunrise_OptionalRecordingPreservesEveryTransitionAndSupportsReplay()
    {
        var game = LoadSample("GinAndSunriseGame.json");
        ISlotEngine engine = new SlotEngine();
        RoundAction[] actions =
        [
            new RoundAction.Start("optional-recording", 40),
            RoundAction.PlayGamble.From(new HigherCardAction("deal")),
            RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)),
            RoundAction.PlayGamble.From(new HigherCardAction("collect"))
        ];
        int[] values = [16, 22, 42, 19, 5, 0, 0, 0, 0, 0];
        var directSource = new Tape(values);
        var recordedSource = new Tape(values);
        var steps = new List<RoundReplayStep>();
        RoundState? directState = null;
        RoundState? recordedState = null;

        foreach (var action in actions)
        {
            var recording = new RecordingDrawSource(recordedSource);
            var direct = engine.Apply(game, directState, action, directSource);
            var recorded = engine.Apply(game, recordedState, action, recording);

            Assert.Equal(RoundStateSerializer.Serialize(game, direct.State), RoundStateSerializer.Serialize(game, recorded.State));
            Assert.Equal(JsonSerializer.Serialize(direct.View), JsonSerializer.Serialize(recorded.View));
            Assert.Equal(directSource.Used, recordedSource.Used);
            steps.Add(new RoundReplayStep(action, recording.Snapshot()));
            directState = direct.State;
            recordedState = recorded.State;
        }

        Assert.Equal(13_744, directState!.FinalPayoutUnits);
        Assert.Equal([5, 5, 0, 0], steps.Select(step => step.Draws.Length));
        Assert.Equal(
            RoundStateSerializer.Serialize(game, directState),
            RoundStateSerializer.Serialize(game, RoundReplay.Replay(game, steps)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(52)]
    public void WithoutRecording_InvalidCardDrawStillFails(int value)
    {
        var game = RoundFixtures.Game();
        var engine = new SlotEngine();
        var start = RoundFixtures.Start(engine, game);

        Assert.Throws<InvalidOperationException>(() => engine.Apply(
            game,
            start.State,
            RoundAction.PlayGamble.From(new HigherCardAction("deal")),
            new Tape(value)));
    }
}
