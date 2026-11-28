using System.Globalization;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Gambles.Triggers;

/// <summary>
/// Counts every occurrence of the configured symbol on the original board, before wild expansion.
/// Independent of cash scatter awards and their optional one-per-reel counting rule.
/// </summary>
public sealed class ScatterCountTrigger : IGambleTrigger
{
    public ScatterCountTrigger(SymbolId symbol, int minimumCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumCount);
        Symbol = symbol;
        MinimumCount = minimumCount;
    }

    public SymbolId Symbol { get; }
    public int MinimumCount { get; }
    public string ConfigurationKey => string.Create(CultureInfo.InvariantCulture, $"scatter-count-v1:symbol={Symbol.Value}:minimum={MinimumCount}");

    public void ValidateRules(GameDefinition game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (!game.Symbols.Contains(Symbol) || MinimumCount > (long)game.ReelCount * game.VisibleRows)
        {
            throw new ArgumentException("The trigger requires a declared symbol and a count within the board geometry.");
        }
    }

    public bool Matches(SpinEvaluation spin)
    {
        ArgumentNullException.ThrowIfNull(spin);
        return spin.OriginalGrid.Cells.Count(cell => cell.Symbol == Symbol) >= MinimumCount;
    }
}
