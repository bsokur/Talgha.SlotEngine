using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Spins.Validation;

internal static class SpinRequestValidator
{
    internal static void Validate(GameDefinition game, SpinRequest request)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(request);
        IdentityText.Require(request.EvaluationId, nameof(request.EvaluationId));
        if (!game.Bets.Allows(request.StakeUnits))
        {
            throw new ArgumentException("Unsupported total stake.", nameof(request));
        }
    }
}
