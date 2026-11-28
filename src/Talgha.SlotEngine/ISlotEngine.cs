using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine;

/// <summary>Public gameplay API: complete round transitions, state projection, and standalone spin calculation.</summary>
public interface ISlotEngine : IRoundEngine
{
    /// <summary>The host owns charging, settlement, persistence, and durable random allocations.</summary>
    SpinEvaluation Evaluate(GameDefinition game, SpinRequest request, IRandomDrawSource draws);
}
