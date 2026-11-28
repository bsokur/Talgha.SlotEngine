using System.Collections.Frozen;
using System.Collections.Immutable;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Wilds;

/// <summary>Allows each configured wild to substitute for each configured ordinary paying target.</summary>
public sealed class OrdinaryWildSubstitution : ISymbolSubstitutionPolicy, IGameRulesValidator
{
    /// <summary>Creates substitution rules from disjoint wild and target symbol sets.</summary>
    /// <param name="wilds">Actual symbols that may substitute; an empty set disables substitution.</param>
    /// <param name="targets">Ordinary paying symbols that the wilds may represent.</param>
    public OrdinaryWildSubstitution(
        IEnumerable<SymbolId> wilds,
        IEnumerable<SymbolId> targets)
    {
        ArgumentNullException.ThrowIfNull(wilds);
        ArgumentNullException.ThrowIfNull(targets);
        Wilds = wilds.ToFrozenSet();
        Targets = targets.ToFrozenSet();
        if (Wilds.Overlaps(Targets))
        {
            throw new ArgumentException("Wild symbols cannot be substitution targets.");
        }

        InvolvedSymbols = Wilds.Concat(Targets).ToImmutableHashSet();
    }

    public FrozenSet<SymbolId> Wilds { get; }
    public FrozenSet<SymbolId> Targets { get; }
    public ImmutableHashSet<SymbolId> InvolvedSymbols { get; }

    public string ConfigurationKey
    {
        get
        {
            string wilds = string.Join(',', Wilds.OrderBy(symbol => symbol.Value).Select(symbol => symbol.Value));
            string targets = string.Join(',', Targets.OrderBy(symbol => symbol.Value).Select(symbol => symbol.Value));
            return $"ordinary-wild-v1:{wilds}:{targets}";
        }
    }

    public bool CanSubstitute(SymbolId actual, SymbolId target) => Wilds.Contains(actual) && Targets.Contains(target);

    public bool IsWildSource(SymbolId symbol) => Wilds.Contains(symbol);

    public void Validate(GameDefinition game) => ValidateRules(game.ValidationContext);

    public void ValidateRules(GameValidationContext rules)
    {
        if (InvolvedSymbols.Any(symbol => !rules.HasSymbol(symbol)))
        {
            throw new ArgumentException("Wild configuration references an unknown symbol.");
        }
    }
}
