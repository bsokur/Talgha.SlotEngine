namespace Talgha.SlotEngine.Configuration;

/// <summary>Immutable, deterministic component. Its key and declarations cover all behavior and payout bounds.</summary>
public interface IGameComponent
{
    /// <summary>Stable identifier including implementation version and all behavior settings.</summary>
    string ConfigurationKey { get; }

    /// <summary>Checks the captured rules before gameplay can execute.</summary>
    void ValidateRules(GameValidationContext rules);
}
