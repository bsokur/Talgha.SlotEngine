using System.Collections.Frozen;
using System.Collections.Immutable;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Configuration.Validation;
using Talgha.SlotEngine.Definitions.Validation;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Gambles.Configuration;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Limits;
using Talgha.SlotEngine.Rounds;
using Talgha.SlotEngine.Scatters;
using Talgha.SlotEngine.Wilds;
using Talgha.SlotEngine.Wins;

namespace Talgha.SlotEngine.Definitions;

/// <summary>
/// Immutable game data and policies used by <see cref="SlotEngine"/>.
/// Omitted policies select ordinary paylines, no scatters or expanding wilds, and no payout cap.
/// </summary>
public sealed class GameDefinition
{
    private readonly FrozenDictionary<(SymbolId Symbol, int Count), PaytableEntry> _awards;
    private readonly FrozenSet<SymbolId> _symbolIndex;
    private readonly CompiledGameRules? _compiledRules;

    /// <summary>
    /// Captures game data, supplies defaults for omitted policies, validates all components, and calculates the canonical fingerprint.
    /// Use <see cref="GameDefinitionBuilder"/> for named settings, including optional gamble rules.
    /// </summary>
    public GameDefinition(
        string gameId,
        string mathVersion,
        int visibleRows,
        IEnumerable<SymbolId> symbols,
        IEnumerable<ReelStrip> reels,
        IEnumerable<Payline> paylines,
        IEnumerable<PaytableEntry> paytable,
        BetDefinition bets,
        IWinLimitPolicy? winLimit = null,
        IWinEvaluator? wins = null,
        IGridGenerator? gridGenerator = null,
        IScatterEvaluator? scatters = null,
        ExpandingWildPolicy? expandingWilds = null)
        : this(new GameDefinitionBuilder
        {
            GameId = gameId,
            MathVersion = mathVersion,
            VisibleRows = visibleRows,
            Symbols = symbols,
            Reels = reels,
            Paylines = paylines,
            Paytable = paytable,
            Bets = bets,
            Policies = new GamePolicies
            {
                WinLimit = winLimit,
                Wins = wins,
                GridGenerator = gridGenerator,
                Scatters = scatters,
                ExpandingWilds = expandingWilds
            }
        })
    {
    }

    internal GameDefinition(GameDefinitionBuilder builder)
    {
        ValidateRequiredSettings(builder);

        // Capture the supplied data before validation or any custom policy callback.
        GameId = builder.GameId;
        MathVersion = builder.MathVersion;
        VisibleRows = builder.VisibleRows;
        Symbols = builder.Symbols.ToImmutableArray();
        Reels = builder.Reels.ToImmutableArray();
        Paylines = builder.Paylines.ToImmutableArray();
        Paytable = builder.Paytable.ToImmutableArray();
        Bets = builder.Bets;
        GambleRules = builder.GambleRules;
        GambleFeature = builder.GambleFeature;
        RoundRules = builder.RoundRules;

        // Reject invalid base data before invoking policy code.
        _symbolIndex = Symbols.ToFrozenSet();
        _awards = ValidateAndIndexAwards();
        MaximumPaytableMultiplier = Paytable.IsEmpty ? null : Paytable.Max(entry => entry.Multiplier);

        // Resolve defaults before capturing evaluator declarations and computing the fingerprint.
        var policies = builder.Policies;
        WinLimit = policies.WinLimit ?? new NoWinLimit();
        Wins = policies.Wins ?? PaylineWinEvaluator.CreateDefault();
        GridGenerator = policies.GridGenerator ?? new ReelStripGridGenerator();
        Scatters = policies.Scatters ?? new NoScatters();
        ExpandingWilds = policies.ExpandingWilds;

        PayingSymbolSet = CapturePayingSymbols();
        PayingSymbols = PayingSymbolSet.OrderBy(symbol => symbol.Value).ToImmutableArray();

        // Validation callbacks may read the completed rule data and its fingerprint.
        ValidationContext = new GameValidationContext(this);
        Fingerprint = GameDefinitionFingerprint.Compute(this);
        ValidateRoundComposition();
        var compiledRules = GameConfigurationValidator.ValidateAndCompile(this);
        ValidateAdditionalAwardBounds(compiledRules);

        // Enable gameplay only after every check passes; callbacks may have retained this instance.
        _compiledRules = compiledRules;
    }

    private void ValidateRoundComposition()
    {
        if (GambleFeature is not null && (GambleRules is not null || RoundRules?.Version != Rounds.RoundRules.ModularVersion))
        {
            throw new ArgumentException("A gamble feature requires modular round rules and cannot coexist with legacy gamble rules.");
        }
        if (RoundRules?.Version == Rounds.RoundRules.ModularVersion && GambleRules is not null)
        {
            throw new ArgumentException("Modular rounds use gambleFeature rather than legacy gamble rules.");
        }
        GambleFeature?.ValidateRules(this);
    }

    private void ValidateAdditionalAwardBounds(CompiledGameRules rules)
    {
        if (GambleFeature is not { Funding.IsAdditionalAward: true } feature)
        {
            return;
        }
        foreach (var limits in rules.LimitsByStake.Values)
        {
            long rawMaximum = checked(limits.MaximumOrdinaryAward + limits.MaximumScatterAward);
            long spinMaximum = limits.SpinCap is long cap ? Math.Min(rawMaximum, cap) : rawMaximum;
            if (feature.Module.MaximumPayoutUnits > long.MaxValue - spinMaximum)
            {
                throw new ArgumentException("The base spin and additional gamble award can overflow round payout accounting.");
            }
        }
    }

    private FrozenDictionary<(SymbolId Symbol, int Count), PaytableEntry> ValidateAndIndexAwards()
    {
        GameDefinitionValidator.Validate(this);
        return Paytable.ToFrozenDictionary(entry => (entry.Symbol, entry.MatchCount));
    }

    private ImmutableHashSet<SymbolId> CapturePayingSymbols()
    {
        var symbols = Wins.GetPayingSymbols(Paytable)
            ?? throw new ArgumentException("Win evaluator must declare its paying symbols.");
        return symbols.WithComparer(EqualityComparer<SymbolId>.Default);
    }

    private static void ValidateRequiredSettings(GameDefinitionBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder.Symbols, "symbols");
        ArgumentNullException.ThrowIfNull(builder.Reels, "reels");
        ArgumentNullException.ThrowIfNull(builder.Paylines, "paylines");
        ArgumentNullException.ThrowIfNull(builder.Paytable, "paytable");
        ArgumentNullException.ThrowIfNull(builder.Bets, "bets");
        ArgumentNullException.ThrowIfNull(builder.Policies, "policies");
    }

    public string GameId { get; }
    /// <summary>Host-defined version identifying this game's mathematical rules.</summary>
    public string MathVersion { get; }
    public int VisibleRows { get; }
    public int ReelCount => Reels.Length;
    public ImmutableArray<SymbolId> Symbols { get; }
    public ImmutableArray<ReelStrip> Reels { get; }
    /// <summary>Configured line paths; built-in paylines divide the total stake equally among these lines.</summary>
    public ImmutableArray<Payline> Paylines { get; }
    public ImmutableArray<PaytableEntry> Paytable { get; }
    internal long? MaximumPaytableMultiplier { get; }
    public GambleRules? GambleRules { get; }
    public GambleFeature? GambleFeature { get; }
    /// <summary>Optional versioned composition of the spin and post-spin features.</summary>
    public RoundRules? RoundRules { get; }
    public BetDefinition Bets { get; }
    /// <summary>Symbols the win evaluator can award, ordered by symbol ID.</summary>
    public ImmutableArray<SymbolId> PayingSymbols { get; }
    internal ImmutableHashSet<SymbolId> PayingSymbolSet { get; }
    internal ImmutableHashSet<SymbolId> SubstitutionSymbolSet => CompiledRules.SubstitutionSymbols;
    internal ImmutableHashSet<SymbolId> ScatterSymbolSet => CompiledRules.ScatterSymbols;
    public IGridGenerator GridGenerator { get; }
    /// <summary>Policy evaluating base ordinary awards and declaring their bounds; defaults to payline evaluation.</summary>
    public IWinEvaluator Wins { get; }
    public IScatterEvaluator Scatters { get; }
    /// <summary>Optional expansion of visible wilds on configured reels before payline evaluation.</summary>
    public ExpandingWildPolicy? ExpandingWilds { get; }
    public IWinLimitPolicy WinLimit { get; }
    /// <summary>
    /// Canonical hash of game data, component configuration, and engine rules used to bind persisted state.
    /// Available to legacy component validation callbacks after all public rule data is populated.
    /// </summary>
    public string Fingerprint { get; }

    internal GameValidationContext ValidationContext { get; }

    internal bool HasSymbol(SymbolId symbol) => _symbolIndex.Contains(symbol);

    // A legacy validation callback can retain the definition, even if construction later fails.
    private CompiledGameRules CompiledRules => _compiledRules
        ?? throw new InvalidOperationException("The game must complete validation before executing gameplay.");

    internal void RequireCompletedConstruction() => _ = CompiledRules;

    internal StakePayoutLimits GetPayoutLimits(long stake) => CompiledRules.LimitsByStake[stake];

    // Order is part of the canonical fingerprint and must remain stable.
    internal IGameComponent[] Components => ExpandingWilds is null
        ? [GridGenerator, Wins, Scatters, WinLimit]
        : [GridGenerator, Wins, Scatters, WinLimit, ExpandingWilds];

    internal PaytableEntry? FindAward(SymbolId symbol, int consecutiveCount)
    {
        // Longest qualifying match; missing lengths fall back to shorter entries.
        for (int count = consecutiveCount; count > 0; count--)
        {
            if (_awards.TryGetValue((symbol, count), out var award))
            {
                return award;
            }
        }

        return null;
    }
}
