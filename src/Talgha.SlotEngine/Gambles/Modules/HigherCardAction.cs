namespace Talgha.SlotEngine.Gambles.Modules;

/// <summary>Higher-card decisions: deal, pick, or collect. Only pick accepts a card index, from zero to three.</summary>
public sealed record HigherCardAction(string Kind, int? CardIndex = null);
