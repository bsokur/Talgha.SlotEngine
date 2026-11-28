using System.Collections.Immutable;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Rounds;

/// <summary>
/// Result of one accepted action. Save State and Draws before publishing View.
/// This private result is not a client response or an instruction to pay again on retries.
/// Recording here is in-memory evidence, not durable random allocation.
/// </summary>
public sealed record RoundTransition(
    RoundState State,
    RoundView View,
    ImmutableArray<RecordedDraw> Draws);
