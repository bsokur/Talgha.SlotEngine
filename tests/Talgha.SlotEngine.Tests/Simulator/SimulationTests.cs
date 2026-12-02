using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Simulator.Commands;
using Talgha.SlotEngine.Simulator.Statistics;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Simulator;

public sealed class SimulationTests
{
    [Fact]
    public void StakeOption_PreservesTheEntirePositiveInt64Range()
    {
        Assert.Equal(2_147_483_648L, SimulationOptions.Parse(["simulate", "--stake", "2147483648"]).Stake);
        Assert.Equal(long.MaxValue, SimulationOptions.Parse(["simulate", "--stake", "9223372036854775807"]).Stake);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("9223372036854775808")]
    [InlineData("1.5")]
    public void StakeOption_RejectsNonPositiveFractionalOrOverflowingValues(string stake) =>
        Assert.ThrowsAny<ArgumentException>(() => SimulationOptions.Parse(["simulate", "--stake", stake]));

    [Fact]
    public void EnumerationVisitsEveryCombinationWithUnequalReelLengths()
    {
        var game = new GameDefinitionBuilder(TinyGame())
        {
            Reels = [new ReelStrip([A]), new ReelStrip([A, B]), new ReelStrip([A, A, B])],
            Paylines = [new Payline(0, [0, 0, 0])],
            Paytable = [new(A, 3, 5)]
        }.Build();

        var statistics = GameSimulation.Enumerate(game, maxCombinations: 6, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(6, statistics.Observations);
        Assert.Equal(600, statistics.TotalStake);
        Assert.Equal(1000, statistics.TotalPayout);
        Assert.Equal(2, statistics.Distribution[500]);
        Assert.Equal(4, statistics.Distribution[0]);
    }

    [Fact]
    public void ExactEnumeration_ReportsIndependentFiveReelDistribution()
    {
        var statistics = GameSimulation.Enumerate(TinyGame(), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(243, statistics.Observations);
        Assert.Equal(81, statistics.Hits);
        Assert.Equal(24300, statistics.TotalStake);
        Assert.Equal(41000, statistics.TotalPayout);
        // With strips A,A,B: A3/B-break=2^3*1*3, A4/B-break=2^4, A5=2^5;
        // B3/A-break=1*2*3, B4/A-break=2, B5=1. Remaining outcomes lose.
        Assert.Equal(
            new (long Payout, long Count)[] { (0, 162), (200, 24), (300, 6), (400, 16), (600, 2), (800, 32), (1200, 1) },
            statistics.Distribution.OrderBy(pair => pair.Key).Select(pair => (pair.Key, pair.Value)));
        Assert.Equal(100m * 41000 / 24300, statistics.RtpPercent);
    }

    [Fact]
    public void Enumeration_UsesRequestedStakeAndEnforcesCombinationBudget()
    {
        var game = TinyGame();

        var statistics = GameSimulation.Enumerate(game, stake: 200, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(48600, statistics.TotalStake);
        Assert.Equal(82000, statistics.TotalPayout);
        Assert.Throws<ArgumentException>(() => GameSimulation.Enumerate(
            game,
            maxCombinations: 242,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => GameSimulation.Enumerate(
            game,
            stake: 101,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void CancelledEnumeration_DoesNotProduceCompletedStatistics()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            GameSimulation.Enumerate(TinyGame(), cancellationToken: cancellation.Token));
    }

    [Fact]
    public void ObservedReturns_UseStakeNormalizedSampleVariance()
    {
        var game = TinyGame();
        var engine = new SlotEngine();
        var statistics = new SpinStatistics();
        statistics.Observe(engine.Evaluate(game, new("win", 100), new Zeros()));
        statistics.Observe(engine.Evaluate(game, new("loss", 100), new Tape(0, 2, 0, 0, 0)));

        Assert.Equal(2, statistics.Observations);
        Assert.Equal(1, statistics.Hits);
        Assert.Equal(200, statistics.TotalStake);
        Assert.Equal(800, statistics.TotalPayout);
        Assert.Equal(4d, statistics.Mean);
        Assert.Equal(32d, statistics.SampleVariance); // Sample variance of returns 8x and 0x.
    }
}
