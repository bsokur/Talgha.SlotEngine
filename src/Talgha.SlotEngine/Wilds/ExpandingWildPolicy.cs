using System.Collections.Immutable;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;

namespace Talgha.SlotEngine.Wilds;

/// <summary>Expands eligible reels containing a visible wild source declared by the win evaluator.</summary>
public sealed class ExpandingWildPolicy : IGameRulesValidator
{
    public ExpandingWildPolicy(SymbolId symbol, IEnumerable<int> reels)
    {
        ArgumentNullException.ThrowIfNull(reels);
        Symbol = symbol;
        Reels = reels.Order().ToImmutableArray();
        if (Reels.IsEmpty || Reels.Any(reel => reel < 0) || Reels.Distinct().Count() != Reels.Length)
        {
            throw new ArgumentException("Expansion needs unique non-negative reel indices.", nameof(reels));
        }
    }

    public SymbolId Symbol { get; }
    public ImmutableArray<int> Reels { get; }
    public string ConfigurationKey => $"visible-wild-expansion-v1:{Symbol.Value}:{string.Join(',', Reels)}";

    public void Validate(GameDefinition game) => ValidateRules(game.ValidationContext);

    public void ValidateRules(GameValidationContext rules)
    {
        if (!rules.HasSymbol(Symbol) || Reels.Any(reel => reel >= rules.ReelCount))
        {
            throw new ArgumentException("Expansion references an unknown symbol or reel.");
        }

        if (!rules.Wins.IsWildSource(Symbol) || !rules.Wins.SubstitutionSymbols.Contains(Symbol)
            || rules.Scatters.Symbols.Contains(Symbol))
        {
            throw new ArgumentException("Expansion requires a declared wild source distinct from the scatter symbols.");
        }
    }

    public WildExpansion Apply(SymbolBoard originalGrid)
    {
        ArgumentNullException.ThrowIfNull(originalGrid);
        var expandedReels = FindExpandingReels(originalGrid);
        if (expandedReels.IsEmpty)
        {
            return new WildExpansion(originalGrid, []);
        }

        var expandedGrid = ExpandReels(originalGrid, expandedReels);
        return new WildExpansion(expandedGrid, expandedReels);
    }

    private ImmutableArray<int> FindExpandingReels(SymbolBoard originalGrid)
    {
        var expanded = ImmutableArray.CreateBuilder<int>();
        foreach (int reel in Reels)
        {
            if (ContainsWild(originalGrid, reel))
            {
                expanded.Add(reel);
            }
        }

        return expanded.DrainToImmutable();
    }

    private SymbolBoard ExpandReels(SymbolBoard originalGrid, ImmutableArray<int> expandedReels)
    {
        var cells = originalGrid.Cells.ToBuilder();
        foreach (int reel in expandedReels)
        {
            for (int row = 0; row < originalGrid.RowCount; row++)
            {
                int index = reel * originalGrid.RowCount + row;
                cells[index] = cells[index] with
                {
                    Symbol = Symbol
                };
            }
        }
        return new SymbolBoard(originalGrid.ReelCount, originalGrid.RowCount, cells.DrainToImmutable());
    }

    private bool ContainsWild(SymbolBoard grid, int reel)
    {
        for (int row = 0; row < grid.RowCount; row++)
        {
            if (grid[reel, row].Symbol == Symbol)
            {
                return true;
            }
        }
        return false;
    }
}
