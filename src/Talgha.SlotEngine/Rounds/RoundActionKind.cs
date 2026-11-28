namespace Talgha.SlotEngine.Rounds;

/// <summary>Available decisions on an existing round. Pick accepts a choice index from zero to three.</summary>
public enum RoundActionKind
{
    Deal,
    Pick,
    Collect,
    PlayGamble
}
