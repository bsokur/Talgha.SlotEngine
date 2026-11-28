using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Scatters;
using Talgha.SlotEngine.Spins.Validation;
using Talgha.SlotEngine.Wins;

namespace Talgha.SlotEngine.Spins;

/// <summary>Calculates one spin. Expansions affect line wins; scatters use the original board.</summary>
public sealed class SpinCalculator
{
    public SpinEvaluation Evaluate(GameDefinition game, SpinRequest request, IRandomDrawSource draws)
    {
        SpinRequestValidator.Validate(game, request);
        ArgumentNullException.ThrowIfNull(draws);

        var limits = game.GetPayoutLimits(request.StakeUnits);
        var sequence = new DrawSequence(request.EvaluationId, draws);
        var generated = game.GridGenerator.Generate(game, sequence);
        SymbolBoardValidator.Validate(game, generated);

        var expansion = game.ExpandingWilds?.Apply(generated.Grid);
        var evaluatedGrid = expansion?.Grid ?? generated.Grid;
        var wins = game.Wins.Evaluate(game, evaluatedGrid, request.StakeUnits);
        long linePayout = WinAwardValidator.ValidateAndTotal(game, wins, evaluatedGrid, limits.MaximumOrdinaryAward);

        var scatters = game.Scatters.Evaluate(game, generated.Grid, request.StakeUnits);
        long scatterPayout = ScatterResultValidator.ValidateAndTotal(game, scatters, generated.Grid, limits.MaximumScatterAward);

        long rawPayout = checked(linePayout + scatterPayout);
        long payout = limits.SpinCap is long maximum ? Math.Min(rawPayout, maximum) : rawPayout;

        return new SpinEvaluation(
            EvaluationId: request.EvaluationId,
            GameId: game.GameId,
            MathVersion: game.MathVersion,
            GameFingerprint: game.Fingerprint,
            EngineVersion: SlotEngine.EngineVersion,
            RulesVersion: SlotEngine.RulesVersion,
            StakeUnits: request.StakeUnits,
            InitialStops: generated.ReelStops,
            OriginalGrid: generated.Grid,
            EvaluatedGrid: evaluatedGrid,
            ExpandedReels: expansion?.ExpandedReels ?? [],
            LineAwards: wins,
            ScatterAwards: scatters,
            RawPayoutUnits: rawPayout,
            TotalPayoutUnits: payout,
            CapAdjustmentUnits: rawPayout - payout,
            EngineBuildId: SlotEngine.BuildId);
    }
}
