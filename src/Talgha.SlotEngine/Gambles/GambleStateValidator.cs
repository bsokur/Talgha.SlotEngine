namespace Talgha.SlotEngine.Gambles;

internal static class GambleStateValidator
{
    internal static void Validate(GambleState state, HigherCardGamble game)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateIdentityAndBounds(state, game);

        if (state.AttemptsUsed == 0)
        {
            ValidateUnplayedState(state);
            return;
        }

        ValidateDeal(state);
        if (state.Status == GambleStatus.AwaitingPick)
        {
            ValidatePendingPick(state, game);
        }
        else
        {
            ValidateResolvedPick(state, game);
        }

        if (state.AmountUnits > 0)
        {
            ValidateAmountProgression(state);
        }
    }

    private static void ValidateIdentityAndBounds(GambleState state, HigherCardGamble game)
    {
        if (!IdentityText.IsValid(state.GambleId) || !IdentityText.IsValid(state.SpinEvaluationId)
            || state.RulesKey != game.Rules.ConfigurationKey || !game.CanOffer(state.InitialAmountUnits)
            || !Enum.IsDefined(state.Status) || state.AttemptsUsed < 0 || state.AttemptsUsed > game.Rules.MaximumAttempts
            || state.AmountUnits < 0 || state.AmountUnits > game.Rules.MaximumPayoutUnits || state.Cards.IsDefault)
        {
            throw new ArgumentException("Gamble state identity, rules, amounts, or attempts are invalid.", nameof(state));
        }
    }

    private static void ValidateUnplayedState(GambleState state)
    {
        if (!state.Cards.IsEmpty || state.SelectedCardIndex is not null || state.LastOutcome is not null
            || state.AmountUnits != state.InitialAmountUnits
            || state.Status is not (GambleStatus.Ready or GambleStatus.Collected))
        {
            throw new ArgumentException("An unplayed gamble has no deal or outcome and retains its initial amount.", nameof(state));
        }
    }

    private static void ValidateDeal(GambleState state)
    {
        if (state.Cards.Length != 5 || state.Cards.Distinct().Count() != 5
            || state.Cards.Any(card => card.Rank is < 2 or > 14 || !Enum.IsDefined(card.Suit)))
        {
            throw new ArgumentException("A deal must contain five distinct standard playing cards.", nameof(state));
        }
    }

    private static void ValidatePendingPick(GambleState state, HigherCardGamble game)
    {
        if (state.SelectedCardIndex is not null || state.LastOutcome is not null || !game.CanOffer(state.AmountUnits))
        {
            throw new ArgumentException("An unpicked deal must have an eligible amount and no selected outcome.", nameof(state));
        }
    }

    private static void ValidateResolvedPick(GambleState state, HigherCardGamble game)
    {
        bool hasLostStatus = state.Status == GambleStatus.Lost;
        bool hasLostOutcome = state.LastOutcome == GambleOutcome.Lost;
        bool hasNoPayout = state.AmountUnits == 0;

        // A loss must agree across the outcome, status, and remaining payout.
        if (state.SelectedCardIndex is not int selected || selected is < 0 or > 3
            || state.LastOutcome != HigherCardGamble.Compare(state.Cards[selected + 1], state.Cards[0])
            || hasLostStatus != hasLostOutcome || hasLostStatus != hasNoPayout)
        {
            throw new ArgumentException("A resolved deal needs a matching selection, outcome, and status.", nameof(state));
        }

        if (state.LastOutcome == GambleOutcome.Tied && !game.CanOffer(state.AmountUnits))
        {
            throw new ArgumentException("A tie retains the amount that was eligible when the deal began.", nameof(state));
        }

        if (state.Status == GambleStatus.Ready && game.StatusAfterPick(state.AmountUnits, state.AttemptsUsed) != GambleStatus.Ready)
        {
            throw new ArgumentException("The gamble cannot remain ready after reaching an attempt or payout limit.", nameof(state));
        }
    }

    private static void ValidateAmountProgression(GambleState state)
    {
        // Each win doubles the amount; undo those doublings to recover the initial gamble amount.
        long amountBeforeWins = state.AmountUnits;
        int requiredWins = 0;
        while (amountBeforeWins > state.InitialAmountUnits && amountBeforeWins % 2 == 0)
        {
            amountBeforeWins /= 2;
            requiredWins++;
        }

        // Dealing uses an attempt before the player resolves it by picking a card.
        int pendingAttempts = state.SelectedCardIndex is null ? 1 : 0;
        int completedAttempts = state.AttemptsUsed - pendingAttempts;
        bool missingRecordedWin = state.LastOutcome == GambleOutcome.Won && requiredWins == 0;
        // A recorded tie needs at least one completed attempt that did not increase the amount.
        bool missingRecordedTie = state.LastOutcome == GambleOutcome.Tied && requiredWins >= completedAttempts;

        if (amountBeforeWins != state.InitialAmountUnits || requiredWins > completedAttempts
            || missingRecordedWin || missingRecordedTie)
        {
            throw new ArgumentException("The amount is inconsistent with the completed gamble attempts.", nameof(state));
        }
    }
}
