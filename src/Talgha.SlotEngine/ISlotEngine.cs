using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine;

/// <summary>Public gameplay API: complete round transitions, state projection, and standalone spin calculation.</summary>
public interface ISlotEngine : IRoundEngine
{
    // Existing spin-only implementations remain usable. They must opt in explicitly to round behavior;
    // a default must never bypass their custom calculation by silently creating a different engine.
    RoundTransition IRoundEngine.Apply(GameDefinition game, RoundState? state, RoundAction action, IRandomDrawSource draws) =>
        throw new NotSupportedException("This implementation supports standalone spins only.");

    void IRoundEngine.ValidateState(GameDefinition game, RoundState state) =>
        throw new NotSupportedException("This implementation supports standalone spins only.");

    RoundView IRoundEngine.Present(GameDefinition game, RoundState state) =>
        throw new NotSupportedException("This implementation supports standalone spins only.");

    /// <summary>The host owns charging, settlement, persistence, and durable random allocations.</summary>
    SpinEvaluation Evaluate(GameDefinition game, SpinRequest request, IRandomDrawSource draws);
}
