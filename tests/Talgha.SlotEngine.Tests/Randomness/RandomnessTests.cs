using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Spins;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Randomness;

public sealed class RandomnessTests
{
    [Fact]
    public void RetryingAndReplayingASpin_ReproduceTheArchivedOutcome()
    {
        var game = LoadSample("GinAndSunriseGame.json");
        var tape = new Tape(16, 22, 42, 19, 5);
        var recording = new RecordingDrawSource(tape);
        var request = new SpinRequest("same-id", 40);
        var engine = new SlotEngine();

        var first = engine.Evaluate(game, request, recording);
        var archived = SpinResultSerializer.Deserialize(SpinResultSerializer.Serialize(first));
        var retry = engine.Evaluate(game, request, recording);
        var transcript = recording.Snapshot();
        var replay = engine.Evaluate(game, request, new ReplayDrawSource(transcript));

        Assert.Equal(6872, archived.TotalPayoutUnits);
        Assert.Equal(new[] { 1, 2, 3 }, archived.ExpandedReels);
        Assert.Equal(5, tape.Used);
        Assert.True(archived.HasSameEvidenceAs(retry));
        Assert.True(archived.HasSameEvidenceAs(replay));
        Assert.Throws<InvalidOperationException>(() => recording.Next(transcript[0].Request with { ExclusiveUpperBound = 99 }));
    }

    [Fact]
    public void Replay_RejectsMissingMismatchedOrOutOfRangeDraws()
    {
        var request = new DrawRequest(
            EvaluationId: "id",
            Ordinal: 0,
            Purpose: "initial/reel/0",
            ExclusiveUpperBound: 4);
        var replay = new ReplayDrawSource([new(request, 2)]);
        Assert.Equal(2, replay.Next(request));
        Assert.Throws<InvalidOperationException>(() => replay.Next(request with { Purpose = "wrong-reel" }));
        Assert.Throws<InvalidOperationException>(() => replay.Next(request with { Ordinal = 1 }));
        Assert.Throws<ArgumentException>(() => new ReplayDrawSource([new(request, 4)]));
        Assert.Throws<ArgumentException>(() => new ReplayDrawSource([new(request, 2), new(request, 2)]));
    }

    [Fact]
    public void ReelStops_AcceptTheArchivedV1RequestIdentities()
    {
        var game = Fixture();
        int[] stops = [4, 3, 2, 1, 0];
        var fixedStops = new FixedReelStops(game, stops);
        var transcript = Enumerable.Range(0, stops.Length)
            .Select(reel => new RecordedDraw(new DrawRequest("archive", reel, $"initial/reel/{reel}", 6), stops[reel]))
            .ToArray();

        stops[0] = 0; // FixedReelStops must retain the stops it was given.
        var spin = new SlotEngine().Evaluate(game, new("archive", 100), new ReplayDrawSource(transcript));

        Assert.Equal(transcript.Select(draw => draw.Value), spin.InitialStops);
        foreach (var draw in transcript)
        {
            Assert.Equal(draw.Value, fixedStops.Next(draw.Request));
        }
    }

    [Theory]
    [InlineData("", 0, "initial/reel/0", 6)]
    [InlineData("id", -1, "initial/reel/0", 6)]
    [InlineData("id", 0, " ", 6)]
    [InlineData("id", 0, "initial/reel/0", 0)]
    public void MalformedRequests_CannotBeRecordedOrRestored(string evaluationId, long ordinal, string purpose, int bound)
    {
        var request = new DrawRequest(evaluationId, ordinal, purpose, bound);
        var tape = new Tape(0);
        var recording = new RecordingDrawSource(tape);

        Assert.ThrowsAny<ArgumentException>(() => recording.Next(request));
        Assert.ThrowsAny<ArgumentException>(() => new ReplayDrawSource([new(request, 0)]));
        Assert.Equal(0, tape.Used);
        Assert.Empty(recording.Snapshot());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(6)]
    public void OutOfRangeRandomness_FailsInsteadOfBecomingALoss(int value) =>
        Assert.Throws<InvalidOperationException>(() => new SlotEngine().Evaluate(Fixture(), new("id", 100), new Tape(value)));
}
