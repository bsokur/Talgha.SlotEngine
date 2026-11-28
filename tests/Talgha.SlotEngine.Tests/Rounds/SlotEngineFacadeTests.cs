using Talgha.SlotEngine.Rounds;
using Talgha.SlotEngine.Spins;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Rounds;

public sealed class SlotEngineFacadeTests
{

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
        Assert.Equal(RoundPhase.GambleActive, engine.Present(game, wrappedRound.State).Phase);
        engine.ValidateState(game, wrappedRound.State);
    }

}
