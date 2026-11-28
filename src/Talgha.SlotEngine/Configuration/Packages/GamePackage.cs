namespace Talgha.SlotEngine.Configuration.Packages;

/// <summary>Data-only configuration for the classic spin profile and optional complete-round rules.</summary>
public sealed class GamePackage
{
    /// <summary>JSON schema version: 1 for legacy settings, 2 for pluggable gamble features.</summary>
    public required int SchemaVersion { get; init; }

    /// <summary>Built-in component profile name: slot-engine-v1.</summary>
    public required string Profile { get; init; }

    /// <summary>Optional gin-and-sunrise layout constraint: five reels, four visible rows, and forty fixed paylines.</summary>
    public string? Layout { get; init; }
    public required string GameId { get; init; }
    public required string MathVersion { get; init; }
    public required int VisibleRows { get; init; }
    public required int[] Symbols { get; init; }

    /// <summary>Reel strips in left-to-right order, with symbols in stop order.</summary>
    public required int[][] Reels { get; init; }

    /// <summary>Line paths, each with one row index per reel.</summary>
    public required PaylinePackage[] Paylines { get; init; }

    /// <summary>Symbol and match-length awards as line-stake multipliers.</summary>
    public required AwardPackage[] Paytable { get; init; }

    /// <summary>Unique positive total stakes in the host's integer accounting unit.</summary>
    public required long[] AllowedStakes { get; init; }
    public GamblePackage? Gamble { get; init; }
    public GambleFeaturePackage? GambleFeature { get; init; }
    /// <summary>Opt-in round lifecycle. Omission retains the existing standalone calculator configuration.</summary>
    public RoundPackage? Round { get; init; }

    public WildPackage? Wilds { get; init; }

    /// <summary>Optional symbol order for resolving equal-paying line award candidates.</summary>
    public int[]? SymbolPriority { get; init; }

    /// <summary>Independent scatter rules evaluated on the original grid.</summary>
    public ScatterPackage[]? Scatters { get; init; }
    public ExpandingWildPackage? ExpandingWilds { get; init; }

    /// <summary>Optional positive multiple of total stake limiting one spin's payable payout.</summary>
    public long? WinLimitMultiplier { get; init; }
}
