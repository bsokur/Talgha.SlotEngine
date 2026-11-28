using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Numerics;
using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Configuration.Validation;

internal static class GameConfigurationValidator
{
    internal static CompiledGameRules ValidateAndCompile(GameDefinition game)
    {
        foreach (var component in game.Components)
        {
            game.ValidationContext.ValidateComponent(component);
        }

        var (substitutions, scatters) = ValidateSymbolRoles(game);
        var limits = CompilePayoutLimits(game);
        return new CompiledGameRules(limits, substitutions, scatters);
    }

    private static (ImmutableHashSet<SymbolId> Substitutions, ImmutableHashSet<SymbolId> Scatters) ValidateSymbolRoles(GameDefinition game)
    {
        var paying = DeclaredSymbols(game, game.PayingSymbolSet, "paying");
        var substitutions = DeclaredSymbols(game, game.Wins.SubstitutionSymbols, "substitution");
        var scatters = DeclaredSymbols(game, game.Scatters.Symbols, "scatter");
        if (paying.Overlaps(scatters))
        {
            throw new ArgumentException("Scatter symbols must not have ordinary awards.");
        }

        if (substitutions.Overlaps(scatters))
        {
            throw new ArgumentException("Wilds cannot substitute for scatter symbols, or share their roles.");
        }

        if (game.ExpandingWilds is not null && scatters.Contains(game.ExpandingWilds.Symbol))
        {
            throw new ArgumentException("An expanding wild cannot also be a scatter symbol.");
        }

        // Retain these immutable declarations so runtime checks use exactly the validated sets.
        return (substitutions, scatters);
    }

    private static FrozenDictionary<long, StakePayoutLimits> CompilePayoutLimits(GameDefinition game)
    {
        long scatterMultiplier = game.Scatters.MaximumAwardMultiplier;
        if (scatterMultiplier < 0)
        {
            throw new ArgumentException("Scatter award bound must be non-negative.");
        }

        var limits = new Dictionary<long, StakePayoutLimits>(game.Bets.AllowedTotalStakeUnits.Length);
        foreach (long stake in game.Bets.AllowedTotalStakeUnits)
        {
            limits.Add(stake, CompileStakePayoutLimits(game, stake, scatterMultiplier));
        }

        return limits.ToFrozenDictionary();
    }

    private static StakePayoutLimits CompileStakePayoutLimits(GameDefinition game, long stake, long scatterMultiplier)
    {
        long? spinCap = game.WinLimit.MaximumPayout(stake);
        if (spinCap is <= 0)
        {
            throw new ArgumentException("A configured win limit must be positive or null for no cap.");
        }

        BigInteger ordinaryBound = game.Wins.MaximumBasePayout(game, stake);
        if (ordinaryBound < 0)
        {
            throw new ArgumentException("Ordinary award bound must be non-negative.");
        }

        BigInteger scatterBound = (BigInteger)stake * scatterMultiplier;
        if (ordinaryBound + scatterBound > long.MaxValue)
        {
            throw new ArgumentException("A spin's raw award can exceed payout storage.");
        }

        return new StakePayoutLimits((long)ordinaryBound, (long)scatterBound, spinCap);
    }

    private static ImmutableHashSet<SymbolId> DeclaredSymbols(
        GameDefinition game,
        ImmutableHashSet<SymbolId> symbols,
        string role)
    {
        if (symbols is null || symbols.Any(symbol => !game.HasSymbol(symbol)))
        {
            throw new ArgumentException($"The {role} role must declare a set of known symbols.");
        }

        return symbols;
    }
}
