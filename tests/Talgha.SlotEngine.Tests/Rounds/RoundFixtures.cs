using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Rounds;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Rounds;

internal static class RoundFixtures
{
    internal static GameDefinition Game(int maximumAttempts = 5, long maximumPayoutUnits = 10_000, bool gamble = true) =>
        new GameDefinitionBuilder
        {
            GameId = "round-test",
            MathVersion = "test-1",
            VisibleRows = 1,
            Symbols = [A, B],
            Reels = Enumerable.Range(0, 3).Select(_ => new ReelStrip([A, B])),
            Paylines = [new Payline(0, [0, 0, 0])],
            Paytable = [new PaytableEntry(A, 3, 2)],
            Bets = new BetDefinition([100]),
            RoundRules = new RoundRules(),
            GambleRules = gamble ? new GambleRules(maximumAttempts, maximumPayoutUnits) : null
        }.Build();

    internal static RoundTransition Start(IRoundEngine engine, GameDefinition game) =>
        engine.Apply(game, null, new RoundAction.Start("round-1", 100), new Tape(0, 0, 0));
}
