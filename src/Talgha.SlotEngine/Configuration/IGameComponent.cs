using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Configuration;

/// <summary>
/// Components must remain immutable and deterministic, and support concurrent calls when shared.
/// ConfigurationKey covers the implementation version and all behavior settings, roles, and bounds.
/// Declarations must cover every possible output. The engine captures declarations and bounds;
/// it neither clones components nor enforces their immutability.
/// </summary>
public interface IGameComponent
{
    /// <summary>Stable identifier including implementation version and every setting that can affect evaluation.</summary>
    string ConfigurationKey { get; }
    /// <summary>
    /// Checks whether this component is compatible with the supplied game; throws ArgumentException for invalid configuration.
    /// Called after rule data, resolved policies and identity are available. Spin execution requires successful validation.
    /// New components should implement <see cref="IGameRulesValidator.ValidateRules"/> through
    /// <see cref="IGameRulesValidator"/> instead. This entry point remains for compatibility.
    /// </summary>
    void Validate(GameDefinition game);
}
