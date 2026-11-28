using System.Collections.Immutable;
using System.Globalization;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Gambles;

/// <summary>
/// Stateless higher-card gamble, independent of reel evaluation. Each attempt deals five unique
/// cards from a fresh 52-card deck. Starting a deal commits the player to picking a card.
/// </summary>
public sealed class HigherCardGamble
{
    public const string RulesVersion = "higher-card-v1";

    public HigherCardGamble(GambleRules rules)
    {
        Rules = rules ?? throw new ArgumentNullException(nameof(rules));
    }

    public GambleRules Rules { get; }

    public bool CanOffer(long amountUnits) => amountUnits > 0 && amountUnits <= Rules.MaximumPayoutUnits / 2;

    public GambleState Create(string gambleId, string spinEvaluationId, long amountUnits)
    {
        IdentityText.Require(gambleId, nameof(gambleId));
        IdentityText.Require(spinEvaluationId, nameof(spinEvaluationId));
        if (!CanOffer(amountUnits))
        {
            throw new ArgumentOutOfRangeException(nameof(amountUnits), "The amount must be positive and eligible to double in full.");
        }

        return new GambleState(
            GambleId: gambleId,
            SpinEvaluationId: spinEvaluationId,
            RulesKey: Rules.ConfigurationKey,
            InitialAmountUnits: amountUnits,
            AmountUnits: amountUnits,
            AttemptsUsed: 0,
            Status: GambleStatus.Ready,
            Cards: [],
            SelectedCardIndex: null,
            LastOutcome: null);
    }

    /// <summary>
    /// Allocates a complete hidden deal. Persist the returned state and its draws before showing
    /// the dealer. Recover failures using the same durable allocations rather than fresh draws.
    /// </summary>
    public GambleState Deal(GambleState state, IRandomDrawSource draws)
    {
        ValidateState(state);
        RequireStatus(state, GambleStatus.Ready);
        ArgumentNullException.ThrowIfNull(draws);

        int attempt = checked(state.AttemptsUsed + 1);
        var sequence = new DrawSequence($"gamble/{state.GambleId}", draws, (long)state.AttemptsUsed * 5);
        int[] deck = Enumerable.Range(0, 52).ToArray();
        var cards = ImmutableArray.CreateBuilder<PlayingCard>(5);
        for (int position = 0; position < 5; position++)
        {
            string purpose = string.Create(CultureInfo.InvariantCulture, $"{Rules.Version}/attempt/{attempt}/card/{position}");
            int drawn = position + sequence.Next(purpose, deck.Length - position);
            (deck[position], deck[drawn]) = (deck[drawn], deck[position]);
            int card = deck[position];
            cards.Add(new PlayingCard(card % 13 + 2, (CardSuit)(card / 13)));
        }

        return state with
        {
            AttemptsUsed = attempt,
            Status = GambleStatus.AwaitingPick,
            Cards = cards.MoveToImmutable(),
            SelectedCardIndex = null,
            LastOutcome = null
        };
    }

    /// <summary>Resolves one of the four choices. Terminal positive amounts are collected in full, never clipped.</summary>
    public GambleState Pick(GambleState state, int cardIndex)
    {
        ValidateState(state);
        RequireStatus(state, GambleStatus.AwaitingPick);
        ArgumentOutOfRangeException.ThrowIfNegative(cardIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cardIndex, 3);

        var outcome = Compare(state.Cards[cardIndex + 1], state.Cards[0]);
        long amount = outcome switch
        {
            GambleOutcome.Won => checked(state.AmountUnits * 2),
            GambleOutcome.Tied => state.AmountUnits,
            GambleOutcome.Lost => 0,
            _ => throw new InvalidOperationException("Unknown gamble outcome.")
        };

        return state with
        {
            AmountUnits = amount,
            Status = StatusAfterPick(amount, state.AttemptsUsed),
            SelectedCardIndex = cardIndex,
            LastOutcome = outcome
        };
    }

    /// <summary>Collects the current amount without revealing a choice, before dealing or between attempts.</summary>
    public GambleState Collect(GambleState state)
    {
        ValidateState(state);
        RequireStatus(state, GambleStatus.Ready);
        return state with { Status = GambleStatus.Collected };
    }

    /// <summary>Checks host-restored state for structural consistency with these rules.</summary>
    public void ValidateState(GambleState state) => GambleStateValidator.Validate(state, this);

    internal GambleStatus StatusAfterPick(long amount, int attemptsUsed) => amount switch
    {
        0 => GambleStatus.Lost,
        _ when attemptsUsed >= Rules.MaximumAttempts || !CanOffer(amount) => GambleStatus.Collected,
        _ => GambleStatus.Ready
    };

    internal static GambleOutcome Compare(PlayingCard player, PlayingCard dealer) => player.Rank.CompareTo(dealer.Rank) switch
    {
        > 0 => GambleOutcome.Won,
        0 => GambleOutcome.Tied,
        _ => GambleOutcome.Lost
    };

    private static void RequireStatus(GambleState state, GambleStatus expected)
    {
        if (state.Status != expected)
        {
            throw new InvalidOperationException($"This action requires {expected}; the gamble is {state.Status}.");
        }
    }
}
