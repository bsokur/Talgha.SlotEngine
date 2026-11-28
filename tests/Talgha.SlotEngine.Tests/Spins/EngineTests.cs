using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Randomness;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Spins;

public sealed class EngineTests
{
    [Fact]
    public void FiveReelEnumeration_MatchesIndependentlyDerivedDistribution()
    {
        var game = TinyGame();
        var distribution = new SortedDictionary<long, int>();
        var engine = new SlotEngine();
        for (int a = 0; a < 3; a++)
        {
            for (int b = 0; b < 3; b++)
            {
                for (int c = 0; c < 3; c++)
                {
                    for (int d = 0; d < 3; d++)
                    {
                        for (int e = 0; e < 3; e++)
                        {
                            long payout = engine.Evaluate(
                                game,
                                new("exact-fixture", 100),
                                new FixedReelStops(game, [a, b, c, d, e])).TotalPayoutUnits;
                            distribution[payout] = distribution.GetValueOrDefault(payout) + 1;
                        }
                    }
                }
            }
        }

        // With strips A,A,B: A3/B-break=2^3*1*3, A4/B-break=2^4, A5=2^5;
        // B3/A-break=1*2*3, B4/A-break=2, B5=1. Remaining outcomes lose.
        Assert.Equal(
            new[] { (0L, 162), (200L, 24), (300L, 6), (400L, 16), (600L, 2), (800L, 32), (1200L, 1) },
            distribution.Select(pair => (pair.Key, pair.Value)));
        Assert.Equal(41000, distribution.Sum(pair => pair.Key * pair.Value));
    }

    [Fact]
    public void EveryClassicPayline_CanWinIndependentlyOnItsOwnPath()
    {
        var classic = LoadSample("GinAndSunriseGame.json");
        Assert.Equal(40, classic.Paylines.Length);
        var game = new GameDefinition(
            gameId: "forty-line-paths",
            mathVersion: "test-1",
            visibleRows: 4,
            symbols: [A, C],
            reels: Enumerable.Range(0, 5).Select(_ => new ReelStrip([A, C])),
            paylines: classic.Paylines,
            paytable: [new PaytableEntry(A, 5, 10)],
            bets: new BetDefinition([400]));

        foreach (var line in game.Paylines)
        {
            var cells = Enumerable.Range(0, 20)
                .Select(index => new SymbolInstance(index, index % 4 == line.Rows[index / 4] ? A : C));
            var award = Assert.Single(game.Wins.Evaluate(game, new SymbolBoard(5, 4, cells), 400));
            Assert.Equal(line.Id, award.PaylineId);
            Assert.Equal(100, award.BasePayoutUnits);
            Assert.Equal(Enumerable.Range(0, 5).Select(reel => new GridPosition(reel, line.Rows[reel])), award.Positions);
        }
    }

    [Fact]
    public void AllFortyLinesPay_WithoutChargingFortyTimesTheTotalStake()
    {
        var classic = LoadSample("GinAndSunriseGame.json");
        var game = new GameDefinition(
            gameId: "forty-line-total",
            mathVersion: "test-1",
            visibleRows: 4,
            symbols: [A],
            reels: Enumerable.Range(0, 5).Select(_ => new ReelStrip([A])),
            paylines: classic.Paylines,
            paytable: [new PaytableEntry(A, 5, 10)],
            bets: new BetDefinition([400, 800]));
        var engine = new SlotEngine();
        var first = engine.Evaluate(game, new("stake-400", 400), new Zeros());
        var second = engine.Evaluate(game, new("stake-800", 800), new Zeros());

        Assert.Equal(40, first.LineAwards.Length);
        Assert.All(first.LineAwards, award => Assert.Equal(100, award.BasePayoutUnits));
        Assert.Equal(400, first.StakeUnits);
        Assert.Equal(4000, first.TotalPayoutUnits);
        Assert.Equal(2 * first.TotalPayoutUnits, second.TotalPayoutUnits);
    }

    [Fact]
    public void MissingExactLength_UsesLongestConfiguredShorterAward()
    {
        var game = new GameDefinition(
            gameId: "fallback",
            mathVersion: "test-1",
            visibleRows: 1,
            symbols: [A],
            reels: Enumerable.Range(0, 5).Select(_ => new ReelStrip([A])),
            paylines: [new Payline(0, [0, 0, 0, 0, 0])],
            paytable: [new PaytableEntry(A, 3, 5)],
            bets: new BetDefinition([100]));

        var result = new SlotEngine().Evaluate(game, new("fallback", 100), new Zeros());

        Assert.Equal(500, result.TotalPayoutUnits);
        Assert.Equal(3, Assert.Single(result.LineAwards).MatchCount);
    }

    [Fact]
    public void UnconfiguredStake_FailsBeforeAllocatingRandomness()
    {
        var draws = new Tape();
        Assert.Throws<ArgumentException>(() => new SlotEngine().Evaluate(Fixture(), new("bad-stake", 101), draws));
        Assert.Equal(0, draws.Used);
    }
}
