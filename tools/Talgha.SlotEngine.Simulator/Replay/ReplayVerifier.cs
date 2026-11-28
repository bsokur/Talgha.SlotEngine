using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Simulator.Replay;

internal static class ReplayVerifier
{
    internal static ReplayVerificationSummary Verify(
        ISlotEngine engine,
        GameDefinition game,
        RecordingDrawSource recording,
        IReadOnlyList<(SpinRequest Request, SpinEvaluation Result)> replayResults,
        CancellationToken cancellationToken = default)
    {
        var draws = recording.Snapshot();
        var replay = new ReplayDrawSource(draws);
        foreach (var (request, result) in replayResults)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var repeated = engine.Evaluate(game, request, replay);
            if (SpinResultSerializer.Serialize(result) != SpinResultSerializer.Serialize(repeated))
            {
                throw new InvalidOperationException("Recorded replay did not reproduce the complete result.");
            }
        }

        return new ReplayVerificationSummary(replayResults.Count, draws.Length);
    }
}
