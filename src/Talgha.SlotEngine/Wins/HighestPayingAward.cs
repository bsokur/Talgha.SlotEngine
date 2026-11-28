using System.Collections.Immutable;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Wins;

/// <summary>Chooses the largest base payout, breaking ties by match count, symbol priority, then symbol identifier.</summary>
public sealed class HighestPayingAward : IAwardSelectionPolicy, IGameRulesValidator
{
    /// <param name="symbolPriority">Symbols in preferred order; omitted symbols follow listed symbols.</param>
    public HighestPayingAward(IEnumerable<SymbolId>? symbolPriority = null)
    {
        SymbolPriority = (symbolPriority ?? []).ToImmutableArray();
        if (SymbolPriority.Distinct().Count() != SymbolPriority.Length)
        {
            throw new ArgumentException("Symbol priority contains duplicates.", nameof(symbolPriority));
        }
    }

    public ImmutableArray<SymbolId> SymbolPriority { get; }

    public string ConfigurationKey => $"highest-payout-v1:{string.Join(',', SymbolPriority.Select(s => s.Value))}";

    public void Validate(GameDefinition game) => ValidateRules(game.ValidationContext);

    public void ValidateRules(GameValidationContext rules)
    {
        if (SymbolPriority.Any(symbol => !rules.HasSymbol(symbol)))
        {
            throw new ArgumentException("Unknown priority symbol.");
        }
    }

    public WinAward? Select(ImmutableArray<WinAward> candidates) => candidates.Length switch
    {
        0 => null,
        1 => candidates[0],
        _ => candidates.OrderByDescending(c => c.BasePayoutUnits).ThenByDescending(c => c.MatchCount)
            .ThenBy(c => Priority(c.Symbol)).ThenBy(c => c.Symbol.Value).First()
    };

    private int Priority(SymbolId symbol)
    {
        int index = SymbolPriority.IndexOf(symbol);
        return index < 0 ? int.MaxValue : index;
    }
}
