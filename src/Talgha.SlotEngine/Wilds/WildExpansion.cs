using System.Collections.Immutable;
using Talgha.SlotEngine.Grid;

namespace Talgha.SlotEngine.Wilds;

/// <summary>The board used for line evaluation and the zero-based reels expanded from visible wilds.</summary>
public sealed record WildExpansion(SymbolBoard Grid, ImmutableArray<int> ExpandedReels);
