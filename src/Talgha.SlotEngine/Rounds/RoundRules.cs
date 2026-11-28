namespace Talgha.SlotEngine.Rounds;

/// <summary>
/// Versioned composition of one spin and an optional gamble.
/// V1 uses the legacy higher-card lifecycle; V2 selects a configured module, trigger, and funding rule.
/// Feature implementations own their permitted actions and completion conditions.
/// </summary>
public sealed record RoundRules
{
    public const string CurrentVersion = "spin-gamble-round-v1";
    public const string ModularVersion = "modular-gamble-round-v2";

    public RoundRules(string version = CurrentVersion)
    {
        if (version is not (CurrentVersion or ModularVersion))
        {
            throw new ArgumentException("The round rules version is unsupported.", nameof(version));
        }
        Version = version;
    }

    public string Version { get; }
    public string ConfigurationKey => Version;
}
