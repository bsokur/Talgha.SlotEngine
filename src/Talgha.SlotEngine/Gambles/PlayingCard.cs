namespace Talgha.SlotEngine.Gambles;

/// <summary>A standard card. Rank is 2 through 14, with ace high; suits do not affect comparison.</summary>
public readonly record struct PlayingCard(int Rank, CardSuit Suit);
