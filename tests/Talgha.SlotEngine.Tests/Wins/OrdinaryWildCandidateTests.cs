using Talgha.SlotEngine.Configuration;
using System.Collections.Immutable;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Wilds;
using Talgha.SlotEngine.Wins;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Wins;

public sealed class OrdinaryWildCandidateTests
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void OptimizedMatchingProducesTheSameEvidenceAsGeneralMatching(bool hasWilds, bool hasTargets)
    {
        var ordinary = new OrdinaryWildSubstitution(hasWilds ? [W] : [], hasTargets ? [A, B] : []);
        GameDefinition CreateGame(ISymbolSubstitutionPolicy substitution) => new(
            gameId: "matching-equivalence",
            mathVersion: "1",
            visibleRows: 1,
            symbols: [A, B, W, S],
            reels: Enumerable.Range(0, 3).Select(_ => new ReelStrip([A, B, W, S])),
            paylines: [new Payline(0, [0, 0, 0])],
            paytable: [new(A, 2, 2), new(A, 3, 5), new(B, 2, 2), new(B, 3, 4), new(W, 2, 1), new(W, 3, 3)],
            bets: new BetDefinition([100]),
            wins: new PaylineWinEvaluator(substitution, new HighestPayingAward()));
        var optimized = CreateGame(ordinary);
        var general = CreateGame(new DelegatingSubstitution(ordinary));
        var engine = new SlotEngine();

        for (int first = 0; first < 4; first++)
        {
            for (int second = 0; second < 4; second++)
            {
                for (int third = 0; third < 4; third++)
                {
                    int[] stops = [first, second, third];
                    var expected = engine.Evaluate(general, new("comparison", 100), new FixedReelStops(general, stops));
                    var actual = engine.Evaluate(optimized, new("comparison", 100), new FixedReelStops(optimized, stops));

                    Assert.True(expected.HasSameEvidenceAs(actual), $"Different evidence for reel stops {string.Join(',', stops)}.");
                }
            }
        }
    }

    [Fact]
    public void CustomSelectorCanChooseALowerPayingWildAward()
    {
        var game = new GameDefinition(
            gameId: "ordinary-wild-candidates",
            mathVersion: "test-1",
            visibleRows: 3,
            symbols: [A, B, C, W, S],
            reels: [new ReelStrip([W, A, S]), new ReelStrip([W, W, W]), new ReelStrip([W, A, W])],
            paylines: [new Payline(0, [0, 0, 0]), new Payline(1, [1, 1, 1]), new Payline(2, [2, 2, 2])],
            paytable: [new(W, 3, 1), new(C, 3, 2), new(B, 3, 3), new(A, 3, 4)],
            bets: new BetDefinition([30]),
            wins: new PaylineWinEvaluator(new OrdinaryWildSubstitution([W], [B, A]), new PreferWildAward()));

        var result = new SlotEngine().Evaluate(game, new("candidates", 30), new Zeros());

        Assert.Equal(new[] { W, A }, result.LineAwards.Select(award => award.Symbol));
        Assert.Equal(50, result.TotalPayoutUnits);
    }

    private sealed class DelegatingSubstitution(OrdinaryWildSubstitution inner) : ISymbolSubstitutionPolicy
    {
        public string ConfigurationKey => inner.ConfigurationKey;
        public ImmutableHashSet<SymbolId> InvolvedSymbols => inner.InvolvedSymbols;
        public bool CanSubstitute(SymbolId actual, SymbolId target) => inner.CanSubstitute(actual, target);
        public bool IsWildSource(SymbolId symbol) => inner.IsWildSource(symbol);
        public void ValidateRules(GameValidationContext game) => inner.ValidateRules(game);
    }

    private sealed class PreferWildAward : IAwardSelectionPolicy
    {
        public string ConfigurationKey => "prefer-wild-award-v1";
        public void ValidateRules(GameValidationContext game)
        {
        }

        public WinAward? Select(ImmutableArray<WinAward> candidates) =>
            candidates.FirstOrDefault(award => award.Symbol == W) ?? candidates.FirstOrDefault();
    }
}
