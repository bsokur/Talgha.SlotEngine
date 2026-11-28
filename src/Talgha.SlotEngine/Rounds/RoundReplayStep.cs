using System.Collections.Immutable;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Rounds;

/// <summary>One accepted action and exactly the draw evidence returned for it. Private replay data, not a client response.</summary>
public sealed record RoundReplayStep(RoundAction Action, ImmutableArray<RecordedDraw> Draws);
