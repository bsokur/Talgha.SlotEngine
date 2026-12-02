using Talgha.SlotEngine.Gambles.Modules;
using System.Collections.Immutable;
using System.Text.Json;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Rounds;

public sealed class RoundReplayTests
{
    [Fact]
    public void WholeRound_ReplaysMultipleDecisionsAndDrawsToTheSameFinalState()
    {
        var engine = new SlotEngine();
        var game = RoundFixtures.Game();
        RoundAction[] actions =
        [
            new RoundAction.Start("replay-round", 100),
            RoundAction.PlayGamble.From(new HigherCardAction("deal")),
            RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)),
            RoundAction.PlayGamble.From(new HigherCardAction("deal")),
            RoundAction.PlayGamble.From(new HigherCardAction("pick", 1)),
            RoundAction.PlayGamble.From(new HigherCardAction("collect"))
        ];
        var source = new Tape(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        var evidence = ImmutableArray.CreateBuilder<RoundReplayStep>();
        RoundState? state = null;
        foreach (var action in actions)
        {
            var recording = new RecordingDrawSource(source);
            var transition = engine.Apply(game, state, action, recording);
            evidence.Add(new RoundReplayStep(action, recording.Snapshot()));
            state = RoundStateSerializer.Deserialize(game, RoundStateSerializer.Serialize(game, transition.State));
        }

        var restoredEvidence = JsonSerializer.Deserialize<RoundReplayStep[]>(JsonSerializer.Serialize(evidence.ToArray()))!;
        var replayed = RoundReplay.Replay(game, restoredEvidence);

        Assert.Equal(800, replayed.FinalPayoutUnits);
        Assert.Equal(6, replayed.Revision);
        Assert.Equal(RoundStateSerializer.Serialize(game, state!), RoundStateSerializer.Serialize(game, replayed));
        Assert.Equal(13, evidence.Sum(step => step.Draws.Length));
        var cardDraws = evidence.SelectMany(step => step.Draws)
            .Where(draw => draw.Request.Purpose.StartsWith("higher-card-v1/", StringComparison.Ordinal)).ToArray();
        Assert.Equal(Enumerable.Range(0, 10).Select(index => (long)index), cardDraws.Select(draw => draw.Request.Ordinal));
        Assert.Equal("higher-card-v1/attempt/2/card/0", cardDraws[5].Request.Purpose);
    }

    [Fact]
    public void Replay_RejectsMissingChangedAndUnusedDraws()
    {
        var game = RoundFixtures.Game();
        var engine = new SlotEngine();
        var action = new RoundAction.Start("round-1", 100);
        var recording = new RecordingDrawSource(new Tape(0, 0, 0));
        engine.Apply(game, null, action, recording);
        var draws = recording.Snapshot();
        var extra = new RecordedDraw(new DrawRequest("unused", 0, "unused", 2), 0);
        var changed = draws[0] with
        {
            Request = draws[0].Request with { Purpose = "changed" }
        };

        Assert.Throws<InvalidOperationException>(() => RoundReplay.Replay(game, [new(action, draws.RemoveAt(0))]));
        Assert.Throws<InvalidOperationException>(() => RoundReplay.Replay(game, [new(action, draws.SetItem(0, changed))]));
        Assert.Throws<InvalidOperationException>(() => RoundReplay.Replay(game, [new(action, draws.Add(extra))]));
        Assert.ThrowsAny<ArgumentException>(() => RoundReplay.Replay(game, [new(action, draws.Add(draws[0]))]));
        Assert.ThrowsAny<ArgumentException>(() => RoundReplay.Replay(game, [new(action, default)]));

        RoundReplayStep[] collectWithUnexpectedDraw =
        [
            new(action, draws),
            new(RoundAction.PlayGamble.From(new HigherCardAction("collect")), [extra])
        ];
        Assert.Throws<InvalidOperationException>(() => RoundReplay.Replay(game, collectWithUnexpectedDraw));
    }

    [Fact]
    public void Replay_RejectsInvalidActionOrderAndEmptyTranscript()
    {
        var game = RoundFixtures.Game();
        Assert.ThrowsAny<ArgumentException>(() => RoundReplay.Replay(game, []));
        Assert.ThrowsAny<ArgumentException>(() => RoundReplay.Replay(game, [new(RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), [])]));
    }

    [Fact]
    public void ActionArchive_RejectsUnregisteredActionKinds()
    {
        const string json = "{\"kind\":\"replace-outcome\"}";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<RoundAction>(json));
    }
}
