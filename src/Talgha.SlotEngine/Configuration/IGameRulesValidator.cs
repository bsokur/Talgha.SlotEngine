using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Configuration;

/// <summary>
/// Preferred validation contract for new components. Implement <see cref="ValidateRules"/>;
/// the default implementation supplies the original <see cref="IGameComponent.Validate"/> contract.
/// Existing explicit Validate implementations retain precedence for compatibility.
/// </summary>
public interface IGameRulesValidator : IGameComponent
{
    void ValidateRules(GameValidationContext rules);

    void IGameComponent.Validate(GameDefinition game) => ValidateRules(game.ValidationContext);
}
