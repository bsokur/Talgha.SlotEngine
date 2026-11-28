using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Limits;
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
        var failingPolicy = new RetainingLimit();
        var builder = new GameDefinitionBuilder(game)
        {
            Policies = new GamePolicies { WinLimit = failingPolicy }
        };

        Assert.Throws<ArgumentException>(() => builder.Build());
        var rejected = Assert.IsType<GameDefinition>(failingPolicy.Definition);
        // Identity alone cannot prove construction succeeded: the callback observes the final fingerprint.
        Assert.Equal(game.Fingerprint, rejected.Fingerprint);
        var draws = new Tape(0, 0, 0, 0, 0);

        Assert.Throws<InvalidOperationException>(() => engine.ValidateState(rejected, started.State));
        Assert.Throws<InvalidOperationException>(() => engine.Present(rejected, started.State));
        Assert.Throws<InvalidOperationException>(() => engine.Apply(rejected, started.State, new RoundAction.Deal(), draws));
        Assert.Throws<InvalidOperationException>(() => engine.Apply(rejected, null, new RoundAction.Start("failed", 100), draws));
        Assert.Throws<InvalidOperationException>(() => RoundStateSerializer.Deserialize(
            rejected,
            RoundStateSerializer.Serialize(game, started.State)));
        Assert.Equal(0, draws.Used);
    }

    private sealed class RetainingLimit : IWinLimitPolicy
    {
        public string ConfigurationKey => new NoWinLimit().ConfigurationKey;
        public GameDefinition? Definition { get; private set; }
        public long? MaximumPayout(long calculationStake) => null;

        public void Validate(GameDefinition game)
        {
            Definition = game;
            throw new ArgumentException("Intentional failure after retaining the definition.");
        }
    }
}
