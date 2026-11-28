using System.Collections.Immutable;
using Talgha.SlotEngine.Gambles;

namespace Talgha.SlotEngine.Rounds;

/// <summary>Public gamble information. Choice cards appear only after a pick has resolved.</summary>
public sealed record GambleView(
    long AmountUnits,
    int AttemptsUsed,
    int RemainingAttempts,
    PlayingCard? Dealer,
    int? SelectedCardIndex,
    GambleOutcome? LastOutcome,
    ImmutableArray<PlayingCard> RevealedChoices);
