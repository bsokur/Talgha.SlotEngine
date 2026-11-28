using System.Collections.Immutable;

namespace Talgha.SlotEngine.Gambles;

/// <summary>
/// Immutable host-owned state, never a public client response: Cards includes unrevealed cards.
/// The host must bind this state to a trusted spin, persist transitions atomically, and settle once.
/// Structural validation is not proof of authenticity or authorization to credit an amount.
/// </summary>
/// <param name="GambleId">Host-assigned identity for this gamble, retained through all attempts.</param>
/// <param name="SpinEvaluationId">The originating completed spin.</param>
/// <param name="RulesKey">The exact rules and limits that created this state.</param>
/// <param name="InitialAmountUnits">The trusted original pending win.</param>
/// <param name="AmountUnits">The current pending amount, or the final collected amount; zero after loss.</param>
/// <param name="AttemptsUsed">Number of allocated deals, including ties and any unpicked deal.</param>
/// <param name="Status">The permitted next action or terminal state.</param>
/// <param name="Cards">Dealer at index 0 and four choices at indices 1 through 4.</param>
/// <param name="SelectedCardIndex">The selected choice, numbered 0 through 3, after resolution.</param>
/// <param name="LastOutcome">The most recently resolved outcome; cleared when another deal starts.</param>
public sealed record GambleState(
    string GambleId,
    string SpinEvaluationId,
    string RulesKey,
    long InitialAmountUnits,
    long AmountUnits,
    int AttemptsUsed,
    GambleStatus Status,
    ImmutableArray<PlayingCard> Cards,
    int? SelectedCardIndex,
    GambleOutcome? LastOutcome);
