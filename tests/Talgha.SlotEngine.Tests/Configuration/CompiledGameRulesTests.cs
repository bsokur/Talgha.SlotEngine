using System.Collections.Immutable;
using System.Numerics;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Limits;
using Talgha.SlotEngine.Wilds;
using Talgha.SlotEngine.Wins;
using Xunit;
using static Talgha.SlotEngine.Tests.Fixtures.EngineFixtures;

namespace Talgha.SlotEngine.Tests.Configuration;

public sealed class CompiledGameRulesTests
{
    [Fact]
    public void RuleValidationRunsForNestedAndTopLevelPolicies()
    {
        var calls = new List<string>();
        var game = new GameDefinitionBuilder(Fixture())
        {
            Policies = new GamePolicies
            {
                Wins = new PaylineWinEvaluator(new OrdinaryWildSubstitution([], []), new RecordingValidator("selection", calls)),
                WinLimit = new RecordingValidator("cap", calls)
            }
        }.Build();

        Assert.Equal(new[] { "selection:" + game.GameId, "cap:" + game.GameId }, calls);
    }

    [Fact]
    public void InvalidBaseDataIsRejectedBeforePolicyValidation()
    {
        var cap = new RetainingCap(100);
        var builder = new GameDefinitionBuilder(Fixture())
        {
            Symbols = [B],
            Policies = new GamePolicies { WinLimit = cap }
        };

        Assert.Throws<ArgumentException>(() => builder.Build());
        Assert.Null(cap.Rules);
    }

    [Fact]
    public void EachAllowedStakeUsesItsOwnValidatedCap()
    {
        var cap = new RulesCap();
        var game = new GameDefinitionBuilder(Fixture()) { Policies = new GamePolicies { WinLimit = cap } }.Build();

        Assert.True(cap.Rules!.HasSymbol(A));
        var engine = new SlotEngine();
        Assert.Equal(50, engine.Evaluate(game, new("first", 100), new Zeros()).TotalPayoutUnits);
        Assert.Equal(100, engine.Evaluate(game, new("second", 200), new Zeros()).TotalPayoutUnits);
    }


    [Fact]
    public void PayoutCallbackFromFailedConstructionCannotPlayOrConsumeDraws()
    {
        var retainingWins = new RetainingWins();
        var builder = new GameDefinitionBuilder(Fixture()) { Policies = new GamePolicies { WinLimit = new RetainingCap(long.MaxValue), Wins = retainingWins } };

        Assert.Throws<ArgumentException>(() => builder.Build());
        var rejected = Assert.IsType<GameDefinition>(retainingWins.Definition);
        var draws = new Tape(0, 0, 0, 0, 0);
        Assert.Throws<InvalidOperationException>(() => new SlotEngine().Evaluate(rejected, new("failed-build", 100), draws));
        Assert.Equal(0, draws.Used);
    }

    [Fact]
    public void DecoratedEvaluatorExpandsOnlyTheDeclaredWildSource()
    {
        var original = WildGame(rows: 2);
        var wins = new ForwardingWins(new PaylineWinEvaluator(new DirectionalSubstitution(), new HighestPayingAward()));
        GameDefinition Build(SymbolId expandingSymbol) => new GameDefinitionBuilder(original)
        {
            Policies = new GamePolicies { Wins = wins, ExpandingWilds = new ExpandingWildPolicy(expandingSymbol, [0]) }
        }.Build();

        var game = Build(W);
        var result = new SlotEngine().Evaluate(game, new("expand", 100), new Tape(2, 0, 0, 0, 0));

        Assert.Equal(new[] { 0 }, result.ExpandedReels);
        Assert.Equal(C, result.OriginalGrid[0, 0].Symbol);
        Assert.Equal(W, result.EvaluatedGrid[0, 0].Symbol);
        Assert.Equal(1_000, result.TotalPayoutUnits);
        Assert.Throws<ArgumentException>(() => Build(A));
    }

    private sealed class ForwardingWins(IWinEvaluator inner) : IWinEvaluator
    {
        public string ConfigurationKey => $"observed-wins-v1[{inner.ConfigurationKey}]";
        public ImmutableHashSet<SymbolId> GetPayingSymbols(ImmutableArray<PaytableEntry> paytable) =>
            inner.GetPayingSymbols(paytable);

        public ImmutableHashSet<SymbolId> SubstitutionSymbols => inner.SubstitutionSymbols;
        public bool IsWildSource(SymbolId symbol) => inner.IsWildSource(symbol);
        public void ValidateRules(GameValidationContext game) => inner.ValidateRules(game);

        public BigInteger MaximumBasePayout(GameDefinition game, long calculationStake) => inner.MaximumBasePayout(game, calculationStake);

        public ImmutableArray<WinAward> Evaluate(GameDefinition game, SymbolBoard grid, long calculationStake) =>
            inner.Evaluate(game, grid, calculationStake);
    }

    private sealed class RecordingValidator(string name, List<string> calls) : IAwardSelectionPolicy, IWinLimitPolicy
    {
        public string ConfigurationKey => "dual-validator-" + name;
        public void ValidateRules(GameValidationContext game) => calls.Add(name + ":" + game.GameId);
        public long? MaximumPayout(long calculationStake) => null;
        public WinAward? Select(ImmutableArray<WinAward> candidates) => candidates.FirstOrDefault();
    }

    private sealed class RulesCap : IWinLimitPolicy
    {
        public GameValidationContext? Rules { get; private set; }
        public string ConfigurationKey => "half-stake-cap-v1";
        public void ValidateRules(GameValidationContext rules) => Rules = rules;

        public long? MaximumPayout(long calculationStake) => calculationStake / 2;
    }

    private sealed class RetainingCap(long cap) : IWinLimitPolicy
    {
        public string ConfigurationKey => $"fixed-cap-v1-{cap}";
        public GameValidationContext? Rules { get; private set; }
        public long? MaximumPayout(long calculationStake) => cap;
        public void ValidateRules(GameValidationContext rules) => Rules = rules;
    }

    private sealed class RetainingWins : IWinEvaluator
    {
        public GameDefinition? Definition { get; private set; }
        public string ConfigurationKey => "retaining-wins";
        public ImmutableHashSet<SymbolId> SubstitutionSymbols => [];
        public ImmutableHashSet<SymbolId> GetPayingSymbols(ImmutableArray<PaytableEntry> paytable) => [A];
        public void ValidateRules(GameValidationContext rules) { }
        public BigInteger MaximumBasePayout(GameDefinition game, long calculationStake)
        {
            Definition = game;
            return -1;
        }
        public ImmutableArray<WinAward> Evaluate(GameDefinition game, SymbolBoard grid, long calculationStake) => [];
    }

    private sealed class DirectionalSubstitution : ISymbolSubstitutionPolicy
    {
        public string ConfigurationKey => "directional-wild-v1";
        public ImmutableHashSet<SymbolId> InvolvedSymbols => [W, A];
        public bool IsWildSource(SymbolId symbol) => symbol == W;
        public bool CanSubstitute(SymbolId actual, SymbolId target) => actual == W && target == A;
        public void ValidateRules(GameValidationContext game) { }
    }
}
