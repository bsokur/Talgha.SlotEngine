namespace Talgha.SlotEngine.Rounds;

/// <summary>
/// Result of one accepted action. The host saves State and its own draw evidence before publishing View.
/// This private result is not a client response or an instruction to pay again on retries.
/// </summary>
public sealed record RoundTransition(
    RoundState State,
    RoundView View);
