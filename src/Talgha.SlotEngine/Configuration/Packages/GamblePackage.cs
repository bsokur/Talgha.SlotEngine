namespace Talgha.SlotEngine.Configuration.Packages;

/// <summary>Opt-in post-spin gamble. The version selects fixed dealing, collection and payout rules.</summary>
public sealed record GamblePackage(string RulesVersion, int MaximumAttempts, long MaximumPayoutUnits);
