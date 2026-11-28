using Talgha.SlotEngine.Configuration.Packages;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Gambles.Configuration;
using Talgha.SlotEngine.Gambles.Triggers;
using Talgha.SlotEngine.Limits;
using Talgha.SlotEngine.Rounds;
using Talgha.SlotEngine.Scatters;
using Talgha.SlotEngine.Wilds;
using Talgha.SlotEngine.Wins;

namespace Talgha.SlotEngine.Configuration;

internal static class GamePackageCompiler
{
    public static GameDefinition Compile(GamePackage package, GambleModuleRegistry modules)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(modules);
        ValidatePackageShape(package);

        return new GameDefinitionBuilder
        {
            GameId = package.GameId,
            MathVersion = package.MathVersion,
            VisibleRows = package.VisibleRows,
            GambleRules = CompileGambleRules(package.Gamble),
            GambleFeature = CompileGambleFeature(package.GambleFeature, modules),
            RoundRules = CompileRoundRules(package.Round),
            Symbols = CompileSymbols(package.Symbols),
            Reels = CompileReels(package.Reels),
            Paylines = CompilePaylines(package.Paylines),
            Paytable = CompilePaytable(package.Paytable),
            Bets = new BetDefinition(package.AllowedStakes),
            Policies = CompilePolicies(package)
        }.Build();
    }

    private static GambleRules? CompileGambleRules(GamblePackage? settings) => settings switch
    {
        null => null,
        { RulesVersion: HigherCardGamble.RulesVersion } rules =>
            new GambleRules(rules.MaximumAttempts, rules.MaximumPayoutUnits),
        _ => throw Invalid("gamble.rulesVersion", "is unsupported")
    };

    private static RoundRules? CompileRoundRules(RoundPackage? settings) => settings switch
    {
        null => null,
        { RulesVersion: RoundRules.CurrentVersion or RoundRules.ModularVersion } rules => new RoundRules(rules.RulesVersion),
        _ => throw Invalid("round.rulesVersion", "is unsupported")
    };

    private static GambleFeature? CompileGambleFeature(GambleFeaturePackage? settings, GambleModuleRegistry modules)
    {
        if (settings is null)
        {
            return null;
        }
        var trigger = CompileTrigger(settings.Trigger);
        var funding = CompileFunding(settings.Funding);
        var module = modules.Compile(settings.Type, settings.RulesVersion, settings.Settings);
        return new GambleFeature(module, trigger, funding);
    }

    private static IGambleTrigger CompileTrigger(GambleTriggerPackage? settings) => settings switch
    {
        { Type: "any-win", Symbol: null, MinimumCount: null } => new AnyWinTrigger(),
        { Type: "scatter-count", Symbol: int symbol, MinimumCount: int count } => new ScatterCountTrigger(new SymbolId(symbol), count),
        _ => throw Invalid("gambleFeature.trigger", "must select any-win or scatter-count with its required fields")
    };

    private static GambleFunding CompileFunding(GambleFundingPackage? settings) => settings switch
    {
        { Type: "spin-payout", AmountUnits: null } => GambleFunding.SpinPayout,
        { Type: "fixed-award", AmountUnits: long amount } => GambleFunding.FixedAward(amount),
        _ => throw Invalid("gambleFeature.funding", "must select spin-payout or fixed-award with amountUnits")
    };

    private static IEnumerable<SymbolId> CompileSymbols(int[] symbols) =>
        symbols.Select(symbol => new SymbolId(symbol));

    // Preserve error precedence by deferring conversion until the definition captures each collection.
    private static IEnumerable<Payline> CompilePaylines(PaylinePackage[] paylines)
    {
        for (int index = 0; index < paylines.Length; index++)
        {
            var line = paylines[index] ?? throw Invalid($"paylines[{index}]", "must not be null");
            yield return new Payline(line.Id, line.Rows);
        }
    }

    private static IEnumerable<PaytableEntry> CompilePaytable(AwardPackage[] paytable)
    {
        for (int index = 0; index < paytable.Length; index++)
        {
            var award = paytable[index] ?? throw Invalid($"paytable[{index}]", "must not be null");
            yield return new PaytableEntry(new SymbolId(award.Symbol), award.MatchCount, award.Multiplier);
        }
    }

    private static GamePolicies CompilePolicies(GamePackage package) => new()
    {
        WinLimit = package.WinLimitMultiplier is long limit ? new TotalStakeWinLimit(limit) : new NoWinLimit(),
        Wins = CompileWins(package),
        Scatters = CompileScatters(package.Scatters),
        ExpandingWilds = package.ExpandingWilds is { } expansion
            ? new ExpandingWildPolicy(new SymbolId(expansion.Symbol), expansion.Reels)
            : null
    };

    private static void ValidatePackageShape(GamePackage package)
    {
        if (package.SchemaVersion is not (GamePackageLoader.SchemaVersion or GamePackageLoader.ModularSchemaVersion))
        {
            throw Invalid("schemaVersion", "is unsupported; use schema version 1 or 2");
        }
        if (package.SchemaVersion == GamePackageLoader.SchemaVersion
            && (package.GambleFeature is not null || package.Round?.RulesVersion == RoundRules.ModularVersion))
        {
            throw Invalid("schemaVersion", "modular round features require schema version 2");
        }

        if (package.Profile != SlotEngine.RulesVersion)
        {
            throw Invalid("profile", "is unsupported; use slot-engine-v1");
        }

        if (package.Symbols is null || package.Symbols.Length is <= 0 or > 4096)
        {
            throw Invalid("symbols", "must contain between 1 and 4096 symbols");
        }

        if (package.Reels is null || package.Reels.Length is <= 0 or > 128)
        {
            throw Invalid("reels", "must contain between 1 and 128 reels");
        }

        if (package.VisibleRows is <= 0 or > 128)
        {
            throw Invalid("visibleRows", "must be between 1 and 128");
        }

        if (package.Paylines is null || package.Paylines.Length > 100_000)
        {
            throw Invalid("paylines", "must be supplied and contain at most 100000 lines");
        }

        if (package.Paytable is null)
        {
            throw Invalid("paytable", "is required");
        }

        if (package.AllowedStakes is null)
        {
            throw Invalid("allowedStakes", "is required");
        }

        if (package.Layout is null)
        {
            return;
        }

        if (package.Layout != "gin-and-sunrise")
        {
            throw Invalid("layout", "is unsupported; use gin-and-sunrise or omit it");
        }

        if (package.Reels.Length != 5 || package.VisibleRows != 4 || package.Paylines.Length != 40)
        {
            throw Invalid("layout", "gin-and-sunrise requires five reels, four visible rows, and forty fixed paylines");
        }
    }

    private static IWinEvaluator CompileWins(GamePackage package)
    {
        var wilds = package.Wilds ?? new WildPackage([], []);
        var symbols = wilds.Symbols ?? throw Invalid("wilds.symbols", "is required");
        var targets = wilds.SubstitutesFor ?? throw Invalid("wilds.substitutesFor", "is required");
        var substitution = new OrdinaryWildSubstitution(
            wilds: CompileSymbols(symbols),
            targets: CompileSymbols(targets));
        var selection = new HighestPayingAward(CompileSymbols(package.SymbolPriority ?? []));
        return new PaylineWinEvaluator(substitution, selection);
    }

    private static IScatterEvaluator CompileScatters(ScatterPackage[]? settings)
    {
        if (settings is null || settings.Length == 0)
        {
            return new NoScatters();
        }

        return new GridScatterPolicy(CompileScatterRules(settings));
    }

    private static IEnumerable<ScatterRule> CompileScatterRules(ScatterPackage[] settings)
    {
        for (int index = 0; index < settings.Length; index++)
        {
            var rule = settings[index] ?? throw Invalid($"scatters[{index}]", "must not be null");
            yield return new ScatterRule(new SymbolId(rule.Symbol), rule.Thresholds, rule.AtMostOnePerReel);
        }
    }

    private static IEnumerable<ReelStrip> CompileReels(int[][] reels)
    {
        for (int index = 0; index < reels.Length; index++)
        {
            var symbols = reels[index] ?? throw Invalid($"reels[{index}]", "must not be null");
            yield return new ReelStrip(CompileSymbols(symbols));
        }
    }

    private static ArgumentException Invalid(string path, string message) =>
        new($"Invalid game package: {path} {message}.", path);
}
