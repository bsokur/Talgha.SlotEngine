using System.Collections.Immutable;
using System.Numerics;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;

namespace Talgha.SlotEngine.Scatters;

/// <summary>Evaluates each scatter independently and pays only its highest qualifying threshold.</summary>
public sealed class GridScatterPolicy : IScatterEvaluator, IGameRulesValidator
{
    public GridScatterPolicy(IEnumerable<ScatterRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var captured = rules.ToImmutableArray();
        if (captured.Any(rule => rule is null) || captured.Select(rule => rule.Symbol).Distinct().Count() != captured.Length)
        {
            throw new ArgumentException("Scatter rules must be non-null and have distinct symbols.", nameof(rules));
        }

        Rules = captured.OrderBy(rule => rule.Symbol.Value).ToImmutableArray();
        Symbols = Rules.Select(rule => rule.Symbol).ToImmutableHashSet();
        BigInteger maximum = Rules.Aggregate(BigInteger.Zero, (sum, rule) => sum + rule.Thresholds[^1].TotalStakeMultiplier);
        if (maximum > long.MaxValue)
        {
            throw new ArgumentException("Combined scatter award exceeds payout storage.", nameof(rules));
        }

        MaximumAwardMultiplier = (long)maximum;
    }

    public ImmutableArray<ScatterRule> Rules { get; }
    public ImmutableHashSet<SymbolId> Symbols { get; }
    public long MaximumAwardMultiplier { get; }

    public string ConfigurationKey =>
        "independent-scatters-v1:" + string.Join('|', Rules.Select(GetRuleConfigurationKey));

    public void Validate(GameDefinition game) => ValidateRules(game.ValidationContext);

    public void ValidateRules(GameValidationContext rules)
    {
        foreach (var rule in Rules)
        {
            int maximumCount = rule.AtMostOnePerReel ? rules.ReelCount : checked(rules.ReelCount * rules.VisibleRows);
            if (!rules.HasSymbol(rule.Symbol) || rule.Thresholds.Any(threshold => threshold.MinimumCount > maximumCount))
            {
                throw new ArgumentException("Scatter rules must use declared symbols and counts fitting the board.");
            }
        }
    }

    public ImmutableArray<ScatterResult> Evaluate(GameDefinition game, SymbolBoard originalGrid, long calculationStake)
    {
        var results = ImmutableArray.CreateBuilder<ScatterResult>();
        foreach (var rule in Rules)
        {
            results.Add(EvaluateRule(rule, originalGrid, calculationStake));
        }

        return results.ToImmutable();
    }

    private static ScatterResult EvaluateRule(ScatterRule rule, SymbolBoard originalGrid, long calculationStake)
    {
        var positions = CollectPositions(rule, originalGrid);
        var award = rule.Thresholds.LastOrDefault(threshold => threshold.MinimumCount <= positions.Length);
        return new ScatterResult(
            Symbol: rule.Symbol,
            Count: positions.Length,
            BasePayoutUnits: checked(calculationStake * (award?.TotalStakeMultiplier ?? 0)),
            Positions: positions);
    }

    private static ImmutableArray<GridPosition> CollectPositions(ScatterRule rule, SymbolBoard originalGrid)
    {
        var positions = ImmutableArray.CreateBuilder<GridPosition>();
        for (int reel = 0; reel < originalGrid.ReelCount; reel++)
        {
            for (int row = 0; row < originalGrid.RowCount; row++)
            {
                if (originalGrid[reel, row].Symbol != rule.Symbol)
                {
                    continue;
                }

                positions.Add(new GridPosition(reel, row));
                if (rule.AtMostOnePerReel)
                {
                    break;
                }
            }
        }
        return positions.ToImmutable();
    }

    private static string GetRuleConfigurationKey(ScatterRule rule)
    {
        var thresholds = rule.Thresholds.Select(threshold =>
            $"{threshold.MinimumCount},{threshold.TotalStakeMultiplier}");

        return $"{rule.Symbol.Value}:{rule.AtMostOnePerReel}:" + string.Join(';', thresholds);
    }
}
