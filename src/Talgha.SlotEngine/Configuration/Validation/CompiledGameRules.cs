using System.Collections.Frozen;
using System.Collections.Immutable;
using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Configuration.Validation;

/// <summary>Engine-owned declarations and bounds captured by successful game validation.</summary>
internal sealed record CompiledGameRules(
    FrozenDictionary<long, StakePayoutLimits> LimitsByStake,
    ImmutableHashSet<SymbolId> SubstitutionSymbols,
    ImmutableHashSet<SymbolId> ScatterSymbols);
