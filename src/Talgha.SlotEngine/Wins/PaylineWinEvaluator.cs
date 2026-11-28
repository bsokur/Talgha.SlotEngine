using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Wilds;

namespace Talgha.SlotEngine.Wins;

/// <summary>Builds left-to-right payline award candidates and selects at most one unchanged award per line.</summary>
public sealed class PaylineWinEvaluator : IWinEvaluator, IGameRulesValidator
{
    private readonly bool _exactMatchesOnly;

    public PaylineWinEvaluator(ISymbolSubstitutionPolicy substitution, IAwardSelectionPolicy selection)
    {
        Substitution = substitution ?? throw new ArgumentNullException(nameof(substitution));
        Selection = selection ?? throw new ArgumentNullException(nameof(selection));
        ConfigurationKey = CreateConfigurationKey(substitution, selection);
        _exactMatchesOnly = substitution is OrdinaryWildSubstitution ordinary
            && (ordinary.Wilds.Count == 0 || ordinary.Targets.Count == 0);
    }

    private static string CreateConfigurationKey(ISymbolSubstitutionPolicy substitution, IAwardSelectionPolicy selection)
    {
        string substitutionKey = substitution.ConfigurationKey;
        string selectionKey = selection.ConfigurationKey;
        ArgumentException.ThrowIfNullOrWhiteSpace(substitutionKey, nameof(substitution));
        ArgumentException.ThrowIfNullOrWhiteSpace(selectionKey, nameof(selection));
        // Preserve existing fingerprints; length-prefix only keys containing the legacy separator.
        return substitutionKey.Contains("][", StringComparison.Ordinal) || selectionKey.Contains("][", StringComparison.Ordinal)
            ? string.Create(CultureInfo.InvariantCulture, $"payline-candidates-v2:{substitutionKey.Length}:{substitutionKey}{selectionKey.Length}:{selectionKey}")
            : $"payline-candidates-v1[{substitutionKey}][{selectionKey}]";
    }

    public ISymbolSubstitutionPolicy Substitution { get; }
    public IAwardSelectionPolicy Selection { get; }

    /// <summary>Creates an evaluator that matches symbols exactly and selects the highest-paying award per line.</summary>
    public static PaylineWinEvaluator CreateDefault() =>
        new(new OrdinaryWildSubstitution([], []), new HighestPayingAward());

    public string ConfigurationKey { get; }

    public ImmutableHashSet<SymbolId> GetPayingSymbols(ImmutableArray<PaytableEntry> paytable) =>
        paytable.Select(entry => entry.Symbol).ToImmutableHashSet();

    public ImmutableHashSet<SymbolId> SubstitutionSymbols => Substitution.InvolvedSymbols;

    public bool IsWildSource(SymbolId symbol) => Substitution.IsWildSource(symbol);

    public BigInteger MaximumBasePayout(GameDefinition game, long calculationStake) =>
        (BigInteger)calculationStake * (game.MaximumPaytableMultiplier
            ?? throw new InvalidOperationException("A payline payout bound requires a paytable."));

    public void Validate(GameDefinition game) => ValidateRules(game.ValidationContext);

    public void ValidateRules(GameValidationContext rules)
    {
        if (rules.Paylines.IsEmpty || rules.Paytable.IsEmpty)
        {
            throw new ArgumentException("Payline evaluation requires paylines and paytable entries.");
        }

        if (rules.Bets.AllowedTotalStakeUnits.Any(stake => stake % rules.Paylines.Length != 0))
        {
            throw new ArgumentException("Each total stake must divide evenly across fixed paylines.");
        }

        rules.ValidateComponent(Substitution);
        rules.ValidateComponent(Selection);
    }

    public ImmutableArray<WinAward> Evaluate(GameDefinition game, SymbolBoard grid, long calculationStake)
    {
        var wins = ImmutableArray.CreateBuilder<WinAward>();
        long lineStake = calculationStake / game.Paylines.Length;
        var candidates = ImmutableArray.CreateBuilder<WinAward>();
        foreach (var line in game.Paylines)
        {
            candidates.Clear();
            CollectCandidatesForLine(game, grid, line, lineStake, candidates);

            var selected = Selection.Select(candidates.ToImmutable());
            if (selected is not null)
            {
                if (!candidates.Contains(selected))
                {
                    throw new InvalidOperationException(
                        "Award selection policy must return an unchanged candidate or null.");
                }

                wins.Add(selected);
            }
        }

        return wins.ToImmutable();
    }

    private void CollectCandidatesForLine(
        GameDefinition game,
        SymbolBoard grid,
        Payline line,
        long lineStake,
        ImmutableArray<WinAward>.Builder candidates)
    {
        if (Substitution is OrdinaryWildSubstitution ordinary)
        {
            var firstSymbol = grid[0, line.Rows[0]].Symbol;
            if (FirstSymbolFixesTarget(firstSymbol, ordinary))
            {
                if (game.PayingSymbolSet.Contains(firstSymbol))
                {
                    // The target is the first symbol, so exact matching can start at reel two.
                    int matchCount = _exactMatchesOnly
                        ? CountExactMatchesFromFirstSymbol(grid, line, firstSymbol)
                        : CountMatchesWithSubstitution(grid, line, firstSymbol);
                    AddCandidate(game, grid, line, firstSymbol, matchCount, lineStake, candidates);
                }
                return;
            }
        }

        // A leading wild or custom policy may match several paying symbols.
        foreach (var target in game.PayingSymbols)
        {
            int matchCount = CountMatchesWithSubstitution(grid, line, target);
            AddCandidate(game, grid, line, target, matchCount, lineStake, candidates);
        }
    }

    // Matches start at the first reel. Without substitution there, no other target can match,
    // even if later reels contain wilds. Custom policies use full candidate enumeration.
    private bool FirstSymbolFixesTarget(SymbolId first, OrdinaryWildSubstitution ordinary) =>
        _exactMatchesOnly || !ordinary.Wilds.Contains(first);

    private void AddCandidate(
        GameDefinition game,
        SymbolBoard grid,
        Payline line,
        SymbolId target,
        int matchCount,
        long lineStake,
        ImmutableArray<WinAward>.Builder candidates)
    {
        // A shorter paytable entry may qualify when the full match length has no entry.
        var award = game.FindAward(target, matchCount);
        if (award is null)
        {
            return;
        }

        var positions = ImmutableArray.CreateBuilder<GridPosition>(award.MatchCount);
        ImmutableArray<GridPosition>.Builder? wildPositions = null;
        for (int reel = 0; reel < award.MatchCount; reel++)
        {
            var position = new GridPosition(reel, line.Rows[reel]);
            positions.Add(position);
            if (!_exactMatchesOnly && grid[reel, position.Row].Symbol != award.Symbol)
            {
                wildPositions ??= ImmutableArray.CreateBuilder<GridPosition>();
                wildPositions.Add(position);
            }
        }
        candidates.Add(new WinAward(
            PaylineId: line.Id,
            Symbol: award.Symbol,
            MatchCount: award.MatchCount,
            PaytableMultiplier: award.Multiplier,
            BasePayoutUnits: checked(lineStake * award.Multiplier),
            Positions: positions.MoveToImmutable(),
            WildPositions: wildPositions?.ToImmutable() ?? []));
    }

    private static int CountExactMatchesFromFirstSymbol(SymbolBoard grid, Payline line, SymbolId firstSymbol)
    {
        // The caller supplies the symbol already matched on the first reel.
        int count = 1;
        while (count < grid.ReelCount && grid[count, line.Rows[count]].Symbol == firstSymbol)
        {
            count++;
        }
        return count;
    }

    private int CountMatchesWithSubstitution(SymbolBoard grid, Payline line, SymbolId targetSymbol)
    {
        int matchCount = 0;
        while (matchCount < grid.ReelCount)
        {
            var actualSymbol = grid[matchCount, line.Rows[matchCount]].Symbol;
            if (actualSymbol != targetSymbol)
            {
                if (!Substitution.CanSubstitute(actualSymbol, targetSymbol))
                {
                    break;
                }

                if (!SubstitutionSymbols.Contains(actualSymbol) || !SubstitutionSymbols.Contains(targetSymbol))
                {
                    throw new InvalidOperationException("Substitution policy used an undeclared symbol.");
                }
            }

            matchCount++;
        }

        return matchCount;
    }
}
