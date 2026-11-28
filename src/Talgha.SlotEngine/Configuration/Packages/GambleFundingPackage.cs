namespace Talgha.SlotEngine.Configuration.Packages;

/// <summary>spin-payout replaces the base entitlement; fixed-award adds a separately funded gamble using amountUnits.</summary>
public sealed record GambleFundingPackage(string Type, long? AmountUnits = null);
