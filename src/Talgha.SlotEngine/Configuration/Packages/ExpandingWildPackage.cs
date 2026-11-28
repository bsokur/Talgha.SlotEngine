namespace Talgha.SlotEngine.Configuration.Packages;

/// <summary>Expands a visible wild to fill its reel when that reel is eligible.</summary>
public sealed class ExpandingWildPackage
{
    public required int Symbol { get; init; }

    /// <summary>Zero-based eligible reel indices.</summary>
    public required int[] Reels { get; init; }
}
