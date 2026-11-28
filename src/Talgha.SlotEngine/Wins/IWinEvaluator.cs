using System.Collections.Immutable;
using System.Numerics;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;

namespace Talgha.SlotEngine.Wins;

/// <summary>Evaluates ordinary grid awards and declares the symbol roles and payout bounds it can produce.</summary>
public interface IWinEvaluator : IGameComponent
{
    /// <summary>
    /// Every symbol this evaluator can award as an ordinary paying symbol.
    /// Derive this declaration from the game's paytable and the evaluator's own configuration.
    /// </summary>
    ImmutableHashSet<SymbolId> GetPayingSymbols(ImmutableArray<PaytableEntry> paytable);

    /// <summary>All wild symbols and substitution targets used by this evaluator.</summary>
    ImmutableHashSet<SymbolId> SubstitutionSymbols { get; }

    /// <summary>Identifies a wild source eligible for expansion. Evaluators can opt in or forward this to their substitution policy.</summary>
    bool IsWildSource(SymbolId symbol) => false;

    /// <summary>
    /// Non-negative conservative bound on the sum of base ordinary awards for any grid at this stake,
    /// before any spin cap. Its inputs must be represented
    /// by the game data or this component's ConfigurationKey.
    /// Construction validation calls this once per allowed stake after the public rules and identity are populated.
    /// </summary>
    /// <param name="game">Game definition containing the evaluator's payout data.</param>
    /// <param name="calculationStake">Total stake in integer currency units used to calculate awards.</param>
    /// <returns>A conservative upper bound in integer currency units, including every ordinary award in a single grid.</returns>
    BigInteger MaximumBasePayout(GameDefinition game, long calculationStake);

    /// <summary>Produces the ordinary awards for the evaluated board before any spin cap.</summary>
    /// <param name="game">Game definition containing the evaluator's rules.</param>
    /// <param name="grid">Current board with stable symbol instance identifiers.</param>
    /// <param name="calculationStake">Total stake in integer accounting units.</param>
    /// <returns>An initialized array of positive awards, or an empty array when the grid has no ordinary wins.</returns>
    ImmutableArray<WinAward> Evaluate(GameDefinition game, SymbolBoard grid, long calculationStake);
}
