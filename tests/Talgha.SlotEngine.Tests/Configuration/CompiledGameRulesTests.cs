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
    public void ExplicitLegacyValidationTakesPrecedenceForNestedAndTopLevelPolicies()
    {
        var calls = new List<string>();
        var game = new GameDefinitionBuilder(Fixture())
        {
            Policies = new GamePolicies
            {
                Wins = new PaylineWinEvaluator(new OrdinaryWildSubstitution([], []), new DualValidator("selection", calls)),
                WinLimit = new DualValidator("cap", calls)
            }
        }.Build();

        Assert.Equal(new[] { "selection:" + game.Fingerprint, "cap:" + game.Fingerprint }, calls);
    }

    [Fact]
    public void InvalidBaseDataIsRejectedBeforePolicyValidation()
    {
        var cap = new LegacyCap(100);
        var builder = new GameDefinitionBuilder(Fixture())
        {
            Symbols = [B],
            Policies = new GamePolicies { WinLimit = cap }
        };

        Assert.Throws<ArgumentException>(() => builder.Build());
        Assert.Null(cap.Definition);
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
    public void LegacyValidationCanReadTheFinalFingerprint()
    {
        var cap = new LegacyCap(100);
        var game = new GameDefinitionBuilder(Fixture())
        {
            Policies = new GamePolicies { WinLimit = cap }
        }.Build();

        Assert.Same(game, cap.Definition);
        Assert.Equal(game.Fingerprint, cap.FingerprintDuringValidation);
    }

    [Fact]
    public void LegacyReferenceFromFailedConstructionCannotPlayOrConsumeDraws()
    {
        var cap = new LegacyCap(0);
        var builder = new GameDefinitionBuilder(Fixture()) { Policies = new GamePolicies { WinLimit = cap } };

        Assert.Throws<ArgumentException>(() => builder.Build());
        var rejected = Assert.IsType<GameDefinition>(cap.Definition);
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
        public void Validate(GameDefinition game) => inner.Validate(game);

        public BigInteger MaximumBasePayout(GameDefinition game, long calculationStake) => inner.MaximumBasePayout(game, calculationStake);

        public ImmutableArray<WinAward> Evaluate(GameDefinition game, SymbolBoard grid, long calculationStake) =>
            inner.Evaluate(game, grid, calculationStake);
    }

    private sealed class DualValidator(string name, List<string> calls) : IAwardSelectionPolicy, IWinLimitPolicy, IGameRulesValidator
    {
        public string ConfigurationKey => "dual-validator-" + name;
        public void Validate(GameDefinition game) => calls.Add(name + ":" + game.Fingerprint);
        public void ValidateRules(GameValidationContext rules) => throw new InvalidOperationException("Explicit Validate must take precedence.");
        public long? MaximumPayout(long calculationStake) => null;
        public WinAward? Select(ImmutableArray<WinAward> candidates) => candidates.FirstOrDefault();
    }

    private sealed class RulesCap : IWinLimitPolicy, IGameRulesValidator
    {
        public GameValidationContext? Rules { get; private set; }
        public string ConfigurationKey => "half-stake-cap-v1";
        public void ValidateRules(GameValidationContext rules) => Rules = rules;

        public long? MaximumPayout(long calculationStake) => calculationStake / 2;
    }

    private sealed class LegacyCap(long cap) : IWinLimitPolicy
    {
        public string ConfigurationKey => $"fixed-cap-v1-{cap}";
        public GameDefinition? Definition { get; private set; }
        public string? FingerprintDuringValidation { get; private set; }
        public long? MaximumPayout(long calculationStake) => cap;
        public void Validate(GameDefinition game)
        {
            Definition = game;
            FingerprintDuringValidation = game.Fingerprint;
        }
    }

    private sealed class DirectionalSubstitution : ISymbolSubstitutionPolicy
    {
        public string ConfigurationKey => "directional-wild-v1";
        public ImmutableHashSet<SymbolId> InvolvedSymbols => [W, A];
        public bool IsWildSource(SymbolId symbol) => symbol == W;
        public bool CanSubstitute(SymbolId actual, SymbolId target) => actual == W && target == A;
        public void Validate(GameDefinition game) { }
    }
}
