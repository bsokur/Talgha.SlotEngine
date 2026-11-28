using Talgha.SlotEngine.Rounds;
using Talgha.SlotEngine.Spins;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Rounds;

public sealed class SlotEngineFacadeTests
{
    [Fact]
    public void LegacySpinOnlyImplementation_DoesNotSilentlyExecuteAnotherEngine()
    {
        ISlotEngine legacy = new LegacySpinEngine();
        var game = RoundFixtures.Game();
        var draws = new Tape(0, 0, 0);
        var spin = legacy.Evaluate(game, new SpinRequest("legacy", 100), draws);
        Assert.Equal(200, spin.TotalPayoutUnits);
        Assert.Throws<NotSupportedException>(() => legacy.Apply(game, null, new RoundAction.Start("round", 100), new Tape()));

        var state = new SlotEngine().Apply(game, null, new RoundAction.Start("round", 100), new Tape(0, 0, 0)).State;
        Assert.Throws<NotSupportedException>(() => legacy.ValidateState(game, state));
        Assert.Throws<NotSupportedException>(() => legacy.Present(game, state));
    }

    [Fact]
    public void PublicFacade_PreservesStandaloneAndRoundComponentResults()
    {
        ISlotEngine engine = new SlotEngine();
        var game = RoundFixtures.Game();
        var request = new SpinRequest("standalone", 100);
        var directSpin = new SpinCalculator().Evaluate(game, request, new Tape(0, 0, 0));
        var wrappedSpin = engine.Evaluate(game, request, new Tape(0, 0, 0));
        Assert.True(directSpin.HasSameEvidenceAs(wrappedSpin));

        var start = new RoundAction.Start("round", 100);
        var directRound = new RoundEngine().Apply(game, null, start, new Tape(0, 0, 0));
        var wrappedRound = engine.Apply(game, null, start, new Tape(0, 0, 0));
        Assert.Equal(
            RoundStateSerializer.Serialize(game, directRound.State),
            RoundStateSerializer.Serialize(game, wrappedRound.State));
        Assert.Equal(directRound.Draws, wrappedRound.Draws);
        Assert.Equal(RoundPhase.GambleReady, engine.Present(game, wrappedRound.State).Phase);
        engine.ValidateState(game, wrappedRound.State);
    }

    private sealed class LegacySpinEngine : ISlotEngine
    {
        public SpinEvaluation Evaluate(GameDefinition game, SpinRequest request, IRandomDrawSource draws) =>
            new SpinCalculator().Evaluate(game, request, draws);
    }
}
