using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Rounds;

/// <summary>Recalculates a complete or in-progress round from its ordered actions and exact draw evidence.</summary>
public static class RoundReplay
{
    /// <summary>
    /// Starts from no state and rejects missing, extra, duplicate, or mismatched draws at every step.
    /// Compare the returned state with the saved snapshot to verify historical calculations.
    /// Replay alone does not authenticate a transcript or authorize another payment.
    /// </summary>
    public static RoundState Replay(GameDefinition game, IEnumerable<RoundReplayStep> steps)
    {
        RoundEngine.RequireRoundRules(game);
        ArgumentNullException.ThrowIfNull(steps);
        var engine = new RoundEngine();
        RoundState? state = null;
        foreach (var step in steps)
        {
            ArgumentNullException.ThrowIfNull(step);
            if (step.Draws.IsDefault)
            {
                throw new ArgumentException("Replay steps must contain an initialized draw array.", nameof(steps));
            }
            var recording = new RecordingDrawSource(new ReplayDrawSource(step.Draws));
            var transition = engine.Apply(game, state, step.Action, recording);
            var usedDraws = recording.Snapshot();
            if (usedDraws.Length != step.Draws.Length
                || !usedDraws.ToHashSet().SetEquals(step.Draws))
            {
                throw new InvalidOperationException("The replay step contains unused or inconsistent draws.");
            }
            state = transition.State;
        }
        return state ?? throw new ArgumentException("A round replay must contain a Start action.", nameof(steps));
    }
}
