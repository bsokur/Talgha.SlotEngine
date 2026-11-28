namespace Talgha.SlotEngine.Rounds;

/// <summary>
/// Versioned composition of one spin and an optional gamble.
/// Selects a configured module, trigger, and funding rule.
/// Feature implementations own their permitted actions and completion conditions.
/// </summary>
public sealed record RoundRules
{
    public const string CurrentVersion = "modular-gamble-round-v2";

    public RoundRules(string version = CurrentVersion)
    {
        if (version != CurrentVersion)
        {
            throw new ArgumentException("The round rules version is unsupported.", nameof(version));
        }
        Version = version;
    }

    public string Version { get; }
    public string ConfigurationKey => Version;
}
