using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Rounds;

internal static class RoundPresentation
{
    internal static RoundView Present(GameDefinition game, RoundState state) =>
        game.RoundRules!.Version == RoundRules.ModularVersion
            ? ModularGambleRound.Present(game, state)
            : LegacyGambleRound.Present(game, state);
}
