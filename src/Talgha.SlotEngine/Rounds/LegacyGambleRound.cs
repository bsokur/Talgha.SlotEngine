using System.Collections.Immutable;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Rounds;

/// <summary>Frozen v1 composition adapter. New gambles use the modular profile.</summary>
internal static class LegacyGambleRound
{
    internal static RoundState Start(GameDefinition game, string roundId, SpinEvaluation spin)
    {
        GambleState? offered = null;
        if (game.GambleRules is { } rules)
        {
            var gamble = new HigherCardGamble(rules);
            if (gamble.CanOffer(spin.TotalPayoutUnits))
            {
                offered = gamble.Create(RoundEngine.GambleId(roundId), spin.EvaluationId, spin.TotalPayoutUnits);
            }
        }
        return new RoundState(roundId, game.RoundRules!.ConfigurationKey, 1, spin, offered);
    }

    internal static RoundState Advance(GameDefinition game, RoundState state, RoundAction action, IRandomDrawSource draws)
    {
        if (state.Phase == RoundPhase.Completed)
        {
            throw new InvalidOperationException("The round's gameplay is complete.");
        }

        var gamble = new HigherCardGamble(game.GambleRules!);
        var updated = action switch
        {
            RoundAction.Deal => gamble.Deal(state.Gamble!, draws),
            RoundAction.Pick pick => gamble.Pick(state.Gamble!, pick.CardIndex),
            RoundAction.Collect => gamble.Collect(state.Gamble!),
            _ => throw new ArgumentException("Unsupported round action.", nameof(action))
        };
        return state with { Revision = checked(state.Revision + 1), Gamble = updated };
    }

    internal static void Validate(GameDefinition game, RoundState state)
    {
        if (state.Feature is not null)
        {
            throw new ArgumentException("A legacy round cannot contain modular feature state.", nameof(state));
        }
        var gamble = game.GambleRules is { } rules ? new HigherCardGamble(rules) : null;
        bool eligible = gamble?.CanOffer(state.Spin.TotalPayoutUnits) == true;
        if (state.Gamble is null)
        {
            if (eligible || state.Revision != 1)
            {
                throw new ArgumentException("An eligible spin must retain its gamble state; a direct result has one revision.", nameof(state));
            }
            return;
        }

        if (!eligible || gamble is null)
        {
            throw new ArgumentException("This spin cannot have a gamble.", nameof(state));
        }
        ValidateGamble(state, gamble);
    }

    private static void ValidateGamble(RoundState state, HigherCardGamble gamble)
    {
        var saved = state.Gamble!;
        gamble.ValidateState(saved);
        if (saved.GambleId != RoundEngine.GambleId(state.RoundId)
            || saved.SpinEvaluationId != state.Spin.EvaluationId
            || saved.InitialAmountUnits != state.Spin.TotalPayoutUnits)
        {
            throw new ArgumentException("The gamble is not bound to this round's spin and payout.", nameof(state));
        }

        // Start counts once; each attempt adds Deal and Pick. Explicit collection adds one more action.
        long expectedRevision = 1 + 2L * saved.AttemptsUsed;
        if (saved.Status == GambleStatus.AwaitingPick)
        {
            expectedRevision--;
        }
        else if (saved.Status == GambleStatus.Collected
            && (saved.AttemptsUsed == 0 || gamble.StatusAfterPick(saved.AmountUnits, saved.AttemptsUsed) == GambleStatus.Ready))
        {
            expectedRevision++;
        }
        if (state.Revision != expectedRevision)
        {
            throw new ArgumentException("The revision does not match the round's gameplay progress.", nameof(state));
        }
    }

    internal static RoundView Present(GameDefinition game, RoundState state)
    {
        GambleView? gamble = state.Gamble is { } saved
            ? new GambleView(
                saved.AmountUnits,
                saved.AttemptsUsed,
                game.GambleRules!.MaximumAttempts - saved.AttemptsUsed,
                saved.Cards.IsEmpty ? null : saved.Cards[0],
                saved.SelectedCardIndex,
                saved.LastOutcome,
                saved.SelectedCardIndex is not null ? saved.Cards.Skip(1).ToImmutableArray() : [])
            : null;

        ImmutableArray<RoundActionKind> actions = state.Phase switch
        {
            RoundPhase.GambleReady => [RoundActionKind.Deal, RoundActionKind.Collect],
            RoundPhase.AwaitingPick => [RoundActionKind.Pick],
            _ => []
        };
        return new RoundView(
            state.RoundId,
            state.Revision,
            state.Phase,
            state.Spin,
            gamble,
            state.PendingPayoutUnits,
            state.FinalPayoutUnits,
            actions);
    }
}
