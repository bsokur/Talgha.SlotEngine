namespace Talgha.SlotEngine.Configuration.Packages;

/// <summary>Built-in package triggers: any-win or scatter-count with symbol and minimumCount.</summary>
public sealed record GambleTriggerPackage(string Type, int? Symbol = null, int? MinimumCount = null);
