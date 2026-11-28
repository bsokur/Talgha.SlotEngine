using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Rounds;

internal static class RoundPresentation
{
    internal static RoundView Present(GameDefinition game, RoundState state) =>
        ModularGambleRound.Present(game, state);
}
