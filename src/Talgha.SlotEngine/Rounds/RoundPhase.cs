namespace Talgha.SlotEngine.Rounds;

/// <summary>Gameplay phase, independent of storage or wallet settlement status.</summary>
public enum RoundPhase
{
    GambleReady,
    AwaitingPick,
    Completed,
    GambleActive
}
