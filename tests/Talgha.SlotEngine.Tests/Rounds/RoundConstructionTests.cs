using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles.Configuration;
using Talgha.SlotEngine.Gambles.Triggers;
using Talgha.SlotEngine.Spins;
using Talgha.SlotEngine.Rounds;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Rounds;

public sealed class RoundConstructionTests
{
    [Fact]
    public void RetainedFailedDefinition_CannotRestorePresentOrAdvanceMatchingRound()
    {
        var game = RoundFixtures.Game();
        var engine = new SlotEngine();
        var started = RoundFixtures.Start(engine, game);
        var failingPolicy = new RetainingTrigger();
        var builder = new GameDefinitionBuilder(game)
        {
            GambleFeature = new GambleFeature(game.GambleFeature!.Module, failingPolicy, game.GambleFeature.Funding)
        };

        Assert.Throws<ArgumentException>(() => builder.Build());
        var rejected = Assert.IsType<GameDefinition>(failingPolicy.Definition);
        // Identity alone cannot prove construction succeeded: the callback observes the final fingerprint.
        Assert.Equal(game.Fingerprint, rejected.Fingerprint);
        var draws = new Tape(0, 0, 0, 0, 0);

        Assert.Throws<InvalidOperationException>(() => engine.ValidateState(rejected, started.State));
        Assert.Throws<InvalidOperationException>(() => engine.Present(rejected, started.State));
        Assert.Throws<InvalidOperationException>(() => engine.Apply(rejected, started.State, RoundAction.PlayGamble.From(new HigherCardAction("deal")), draws));
        Assert.Throws<InvalidOperationException>(() => engine.Apply(rejected, null, new RoundAction.Start("failed", 100), draws));
        Assert.Throws<InvalidOperationException>(() => RoundStateSerializer.Deserialize(
            rejected,
            RoundStateSerializer.Serialize(game, started.State)));
        Assert.Equal(0, draws.Used);
    }

    private sealed class RetainingTrigger : IGambleTrigger
    {
        public string ConfigurationKey => new AnyWinTrigger().ConfigurationKey;
        public GameDefinition? Definition { get; private set; }
        public bool Matches(SpinEvaluation spin) => spin.TotalPayoutUnits > 0;

        public void ValidateRules(GameDefinition game)
        {
            Definition = game;
            throw new ArgumentException("Intentional failure after retaining the definition.");
        }
    }
}
