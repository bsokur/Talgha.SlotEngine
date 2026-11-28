using System.Collections.Immutable;

namespace Talgha.SlotEngine.Gambles.Modules;

/// <summary>Card-module public projection. Choice cards are absent until the selected outcome has resolved.</summary>
public sealed record HigherCardView(
    long AmountUnits,
    int AttemptsUsed,
    int RemainingAttempts,
    PlayingCard? Dealer,
    int? SelectedCardIndex,
    GambleOutcome? LastOutcome,
    ImmutableArray<PlayingCard> RevealedChoices);
