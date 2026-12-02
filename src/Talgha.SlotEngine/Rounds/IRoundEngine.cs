using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Rounds;

/// <summary>Complete gameplay transitions with explicit state and host-supplied randomness; no external effects.</summary>
public interface IRoundEngine
{
    /// <summary>
    /// Only Start accepts null state. An existing round cannot be replaced, including after completion.
    /// Uses the supplied draw source directly, without recording or memoization.
    /// Callers can opt into in-memory capture by supplying a RecordingDrawSource.
    /// </summary>
    RoundTransition Apply(GameDefinition game, RoundState? state, RoundAction action, IRandomDrawSource draws);

    /// <summary>Checks structural consistency and release binding, not authenticity or historical game mathematics.</summary>
    void ValidateState(GameDefinition game, RoundState state);

    /// <summary>Validates and projects saved state without advancing gameplay or drawing randomness.</summary>
    RoundView Present(GameDefinition game, RoundState state);
}
