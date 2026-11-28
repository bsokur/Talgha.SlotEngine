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
            var transition = engine.Apply(game, state, action, source);
            evidence.Add(new RoundReplayStep(action, transition.Draws));
            state = RoundStateSerializer.Deserialize(game, RoundStateSerializer.Serialize(game, transition.State));
        }

        var restoredEvidence = JsonSerializer.Deserialize<RoundReplayStep[]>(JsonSerializer.Serialize(evidence.ToArray()))!;
        var replayed = RoundReplay.Replay(game, restoredEvidence);

        Assert.Equal(800, replayed.FinalPayoutUnits);
        Assert.Equal(6, replayed.Revision);
        Assert.Equal(RoundStateSerializer.Serialize(game, state!), RoundStateSerializer.Serialize(game, replayed));
        Assert.Equal(13, evidence.Sum(step => step.Draws.Length));
        Assert.Equal(10, evidence.SelectMany(step => step.Draws).Count(draw => draw.Request.Purpose.StartsWith("higher-card-v1/", StringComparison.Ordinal)));
    }

    [Fact]
    public void Replay_RejectsMissingChangedAndUnusedDraws()
    {
        var game = RoundFixtures.Game();
        var engine = new SlotEngine();
        var action = new RoundAction.Start("round-1", 100);
        var start = engine.Apply(game, null, action, new Tape(0, 0, 0));
        var extra = new RecordedDraw(new DrawRequest("unused", 0, "unused", 2), 0);
        var changed = start.Draws[0] with
        {
            Request = start.Draws[0].Request with { Purpose = "changed" }
        };

        Assert.Throws<InvalidOperationException>(() => RoundReplay.Replay(game, [new(action, start.Draws.RemoveAt(0))]));
        Assert.Throws<InvalidOperationException>(() => RoundReplay.Replay(game, [new(action, start.Draws.SetItem(0, changed))]));
        Assert.Throws<InvalidOperationException>(() => RoundReplay.Replay(game, [new(action, start.Draws.Add(extra))]));

        RoundReplayStep[] collectWithUnexpectedDraw =
        [
            new(action, start.Draws),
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
