using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Scatters;
using Talgha.SlotEngine.Spins;
using Talgha.SlotEngine.Spins.Validation;
using Talgha.SlotEngine.Wins;

namespace Talgha.SlotEngine.Rounds;

internal static class RoundStateValidator
{
    internal static void Validate(GameDefinition game, RoundState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!IdentityText.IsValid(state.RoundId) || state.RulesKey != game.RoundRules!.ConfigurationKey
            || state.Revision < 1 || state.Spin is null)
        {
            throw new ArgumentException("Round identity, rules, revision, or spin is invalid.", nameof(state));
        }

        ValidateSpin(game, state);
        if (game.RoundRules.Version == RoundRules.ModularVersion)
        {
            ModularGambleRound.Validate(game, state);
            return;
        }
        LegacyGambleRound.Validate(game, state);
    }

    private static void ValidateSpin(GameDefinition game, RoundState state)
    {
        var spin = state.Spin;
        if (spin.EvaluationId != RoundEngine.SpinId(state.RoundId)
            || spin.GameId != game.GameId || spin.MathVersion != game.MathVersion
            || spin.GameFingerprint != game.Fingerprint || spin.RulesVersion != SlotEngine.RulesVersion
            || spin.EngineVersion != SlotEngine.EngineVersion || spin.EngineBuildId != SlotEngine.BuildId)
        {
            throw new ArgumentException("The round belongs to a different game, round identity, or engine release.", nameof(state));
        }
        try
        {
            SpinResultValidator.Validate(spin);
        }
        catch (SpinResultValidationException error)
        {
            throw new ArgumentException("The round contains inconsistent spin evidence.", nameof(state), error);
        }
        if (!game.Bets.Allows(spin.StakeUnits) || spin.OriginalGrid.ReelCount != game.ReelCount
            || spin.OriginalGrid.RowCount != game.VisibleRows
            || spin.OriginalGrid.Cells.Any(cell => !game.HasSymbol(cell.Symbol))
            || spin.EvaluatedGrid.Cells.Any(cell => !game.HasSymbol(cell.Symbol)))
        {
            throw new ArgumentException("The spin's stake or board does not match the game.", nameof(state));
        }
        for (int reel = 0; reel < game.ReelCount; reel++)
        {
            if (spin.InitialStops[reel] >= game.Reels[reel].Length)
            {
                throw new ArgumentException("A recorded stop is outside its reel.", nameof(state));
            }
        }
        ValidatePayoutBounds(game, state);
    }

    private static void ValidatePayoutBounds(GameDefinition game, RoundState state)
    {
        var spin = state.Spin;
        var limits = game.GetPayoutLimits(spin.StakeUnits);
        try
        {
            WinAwardValidator.ValidateAndTotal(game, spin.LineAwards, spin.EvaluatedGrid, limits.MaximumOrdinaryAward);
            ScatterResultValidator.ValidateAndTotal(game, spin.ScatterAwards, spin.OriginalGrid, limits.MaximumScatterAward);
        }
        catch (InvalidOperationException error)
        {
            throw new ArgumentException("The spin awards do not match the game's declarations and payout bounds.", nameof(state), error);
        }
        long expectedPayout = limits.SpinCap is long cap ? Math.Min(spin.RawPayoutUnits, cap) : spin.RawPayoutUnits;
        if (spin.TotalPayoutUnits != expectedPayout)
        {
            throw new ArgumentException("The spin payout does not apply the configured spin cap.", nameof(state));
        }
    }

}
