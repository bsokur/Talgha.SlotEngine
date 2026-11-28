using Talgha.SlotEngine.Configuration;
using System.Collections.Immutable;
using System.Numerics;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Limits;
using Talgha.SlotEngine.Scatters;
using Talgha.SlotEngine.Wilds;
using Talgha.SlotEngine.Wins;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Configuration;

public sealed class PolicyContractTests
{
    [Fact]
    public void PayoutLimitsAreCompiledOncePerStakeWithTheCapBeforeTheAwardBound()
    {
        var calls = new List<string>();
        var wins = new TestWins(stake =>
        {
            calls.Add($"award:{stake}");
            return stake;
        });
        var game = Create(wins, stakes: [100, 200], winLimit: new RecordingCap(calls));

        new SlotEngine().Evaluate(game, new("compiled", 100), new Zeros());

        Assert.Equal(new[] { "cap:100", "award:100", "cap:200", "award:200" }, calls);
    }

    [Theory]
    [InlineData("negative")]
    [InlineData("overflow")]
    [InlineData("combined-overflow")]
    public void CustomEvaluatorBound_IsCheckedAtEveryConfiguredStake(string invalid)
    {
        BigInteger bound = invalid switch
        {
            "negative" => -1,
            "overflow" => (BigInteger)long.MaxValue + 1,
            _ => long.MaxValue
        };
        var wins = new TestWins(stake => stake == 1 ? bound : 0);
        var scatters = new TestScatters(invalid == "combined-overflow" ? 1 : 0);

        Assert.Throws<ArgumentException>(() => Create(wins, scatters, stakes: [1, 2]));
    }

    [Theory]
    [InlineData("paying")]
    [InlineData("substitution")]
    public void ScatterSymbol_CannotOverlapAnOrdinaryAwardRole(string role)
    {
        var wins = new TestWins(
            _ => 0,
            paying: role == "paying" ? [S] : [A],
            substitutions: role == "substitution" ? [S] : []);

        Assert.Throws<ArgumentException>(() => Create(wins, new TestScatters()));
    }

    [Fact]
    public void CustomEvaluator_CanRunWithoutBuiltInPaylines()
    {
        var game = new GameDefinition(
            gameId: "custom",
            mathVersion: "test-1",
            visibleRows: 1,
            symbols: [A],
            reels: [new ReelStrip([A])],
            paylines: [],
            paytable: [],
            bets: new BetDefinition([100]),
            wins: new TestWins(_ => 7, [7]));

        Assert.Equal(7, new SlotEngine().Evaluate(game, new("custom", 100), new Zeros()).TotalPayoutUnits);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACapCannotHideAnAwardAboveItsDeclaredBound(bool scatter)
    {
        var wins = new TestWins(_ => scatter ? 0 : 100, scatter ? [] : [101]);
        var scatters = new TestScatters(scatter ? 1 : 0, scatter ? 101 : 0);
        var game = Create(wins, scatters, reelSymbol: scatter ? S : A, winLimit: new TotalStakeWinLimit(1));

        Assert.Throws<InvalidOperationException>(() => new SlotEngine().Evaluate(game, new("bound", 100), new Zeros()));
    }

    [Fact]
    public void OrdinaryBound_AppliesToTheSumEvenIfItExceedsLongMaxValue()
    {
        var game = Create(new TestWins(_ => long.MaxValue, [long.MaxValue, 1]));

        Assert.Throws<InvalidOperationException>(() =>
            new SlotEngine().Evaluate(game, new("oversized-subtotal", 100), new Zeros()));
    }

    [Fact]
    public void OutOfBoundsCustomAward_IsRejected()
    {
        var game = Create(new TestWins(_ => 100, [100], position: new(0, 9)));
        Assert.Throws<InvalidOperationException>(() => new SlotEngine().Evaluate(game, new("bad-position", 100), new Zeros()));
    }

    [Fact]
    public void Selection_CannotInventOrAlterAnAwardCandidate()
    {
        var game = new GameDefinition(
            gameId: "selection",
            mathVersion: "test-1",
            visibleRows: 1,
            symbols: [A, B],
            reels: [new ReelStrip([B])],
            paylines: [new Payline(0, [0])],
            paytable: [new PaytableEntry(A, 1, 1)],
            bets: new BetDefinition([100]),
            wins: new PaylineWinEvaluator(new OrdinaryWildSubstitution([], []), new InventedAward()));

        var error = Assert.Throws<InvalidOperationException>(() =>
            new SlotEngine().Evaluate(game, new("invented", 100), new Zeros()));

        Assert.Contains("candidate", error.Message);
    }

    [Fact]
    public void ScatterEvidence_CannotClaimAnotherSymbol()
    {
        var game = Create(new TestWins(_ => 0), new TestScatters(1, 100, fabricate: true), reelSymbol: A);

        Assert.Throws<InvalidOperationException>(() => new SlotEngine().Evaluate(game, new("false-scatter", 100), new Zeros()));
    }

    private static GameDefinition Create(
        IWinEvaluator wins,
        IScatterEvaluator? scatters = null,
        IEnumerable<long>? stakes = null,
        SymbolId? reelSymbol = null,
        IWinLimitPolicy? winLimit = null) =>
        new(
            gameId: "policy-contract",
            mathVersion: "test-1",
            visibleRows: 1,
            symbols: [A, B, W, S],
            reels: [new ReelStrip([reelSymbol ?? A])],
            paylines: [new Payline(0, [0])],
            paytable: [new PaytableEntry(A, 1, 1)],
            bets: new BetDefinition(stakes ?? [100]),
            wins: wins,
            scatters: scatters,
            winLimit: winLimit);

    private sealed class TestWins(
        Func<long, BigInteger> bound,
        IEnumerable<long>? payouts = null,
        IEnumerable<SymbolId>? paying = null,
        IEnumerable<SymbolId>? substitutions = null,
        GridPosition? position = null) : IWinEvaluator
    {
        private readonly ImmutableArray<long> _payouts = (payouts ?? []).ToImmutableArray();
        private readonly ImmutableHashSet<SymbolId> _paying = (paying ?? [A]).ToImmutableHashSet();
        public ImmutableHashSet<SymbolId> SubstitutionSymbols { get; } = (substitutions ?? []).ToImmutableHashSet();
        public string ConfigurationKey => "test-wins-v1";
        public void ValidateRules(GameValidationContext game)
        {
        }
        public ImmutableHashSet<SymbolId> GetPayingSymbols(ImmutableArray<PaytableEntry> paytable) => _paying;
        public BigInteger MaximumBasePayout(GameDefinition game, long calculationStake) => bound(calculationStake);
        public ImmutableArray<WinAward> Evaluate(GameDefinition game, SymbolBoard grid, long calculationStake) =>
            _paying.Contains(grid[0, 0].Symbol)
                ? _payouts.Select(amount => new WinAward(
                    PaylineId: null,
                    Symbol: grid[0, 0].Symbol,
                    MatchCount: 1,
                    PaytableMultiplier: 1,
                    BasePayoutUnits: amount,
                    Positions: [position ?? new(0, 0)],
                    WildPositions: [])).ToImmutableArray()
                : [];
    }

    private sealed class TestScatters(long maximum = 0, long payout = 0, bool fabricate = false) : IScatterEvaluator
    {
        public ImmutableHashSet<SymbolId> Symbols { get; } = [S];
        public long MaximumAwardMultiplier => maximum;
        public string ConfigurationKey => "test-scatters-v1";
        public void ValidateRules(GameValidationContext game)
        {
        }
        public ImmutableArray<ScatterResult> Evaluate(GameDefinition game, SymbolBoard grid, long calculationStake) =>
            grid[0, 0].Symbol == S || fabricate ? [new(S, 1, payout, [new(0, 0)])] : [new(S, 0, 0, [])];
    }

    private sealed class RecordingCap(List<string> calls) : IWinLimitPolicy
    {
        public string ConfigurationKey => "recording-cap-v1";
        public void ValidateRules(GameValidationContext game) { }
        public long? MaximumPayout(long calculationStake)
        {
            calls.Add($"cap:{calculationStake}");
            return calculationStake;
        }
    }

    private sealed class InventedAward : IAwardSelectionPolicy
    {
        public string ConfigurationKey => "invented-award-v1";
        public void ValidateRules(GameValidationContext game)
        {
        }
        public WinAward? Select(ImmutableArray<WinAward> candidates) =>
            new(
                PaylineId: 0,
                Symbol: A,
                MatchCount: 1,
                PaytableMultiplier: 1,
                BasePayoutUnits: 50,
                Positions: [new(0, 0)],
                WildPositions: []);
    }
}
