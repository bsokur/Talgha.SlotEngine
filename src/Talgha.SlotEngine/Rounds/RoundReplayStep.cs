using System.Collections.Immutable;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Rounds;

/// <summary>One accepted action and exactly the draw evidence captured for it by the caller. Private replay data, not a client response.</summary>
public sealed record RoundReplayStep(RoundAction Action, ImmutableArray<RecordedDraw> Draws);
