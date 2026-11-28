using System.Collections.Immutable;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;

namespace Talgha.SlotEngine.Scatters;

/// <summary>Independent cash awards from the original stopped board, before wild expansion.</summary>
public interface IScatterEvaluator : IGameComponent
{
    ImmutableHashSet<SymbolId> Symbols
    {
        get;
    }
    /// <summary>Sum of the maximum independently payable scatter awards, as total-stake multipliers.</summary>
    long MaximumAwardMultiplier
    {
        get;
    }
    ImmutableArray<ScatterResult> Evaluate(GameDefinition game, SymbolBoard originalGrid, long calculationStake);
}
