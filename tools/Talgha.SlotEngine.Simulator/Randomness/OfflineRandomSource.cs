using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Simulator.Randomness;

// Reproducible offline experiments only. The host supplies production randomness.
internal sealed class OfflineRandomSource(int seed) : IRandomDrawSource
{
    private readonly Random _random = new(seed);
    public int Next(DrawRequest request) => _random.Next(request.ExclusiveUpperBound);
}
