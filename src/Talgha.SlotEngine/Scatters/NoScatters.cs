using System.Collections.Immutable;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;

namespace Talgha.SlotEngine.Scatters;

public sealed class NoScatters : IScatterEvaluator, IGameRulesValidator
{
    public ImmutableHashSet<SymbolId> Symbols { get; } = [];
    public long MaximumAwardMultiplier => 0;
    public string ConfigurationKey => "no-scatters-v1";
    public void Validate(GameDefinition game) => ValidateRules(game.ValidationContext);
    public void ValidateRules(GameValidationContext rules)
    {
    }
    public ImmutableArray<ScatterResult> Evaluate(GameDefinition game, SymbolBoard originalGrid, long calculationStake) => [];
}
