using System.Collections.Immutable;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Grid;

namespace Talgha.SlotEngine.Randomness;

/// <summary>Supplies one explicit stop per reel, matching each request's ordinal, purpose, and strip length.</summary>
public sealed class FixedReelStops : IRandomDrawSource
{
    private readonly ImmutableArray<int> _stops;
    private readonly ImmutableArray<int> _bounds;

    public FixedReelStops(GameDefinition game, IEnumerable<int> stops)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(stops);
        _stops = stops.ToImmutableArray();
        _bounds = game.Reels.Select(reel => reel.Length).ToImmutableArray();
        if (_stops.Length != game.ReelCount)
        {
            throw new ArgumentException("Exactly one stop per reel is required.", nameof(stops));
        }

        for (int reel = 0; reel < game.ReelCount; reel++)
        {
            if (_stops[reel] < 0 || _stops[reel] >= _bounds[reel])
            {
                throw new ArgumentOutOfRangeException(nameof(stops), $"Invalid stop for reel {reel}.");
            }
        }
    }

    public int Next(DrawRequest request)
    {
        DrawRequest.Validate(request);
        if (request.Ordinal >= _stops.Length)
        {
            throw new InvalidOperationException("Fixed reel stops supply exactly one draw per reel.");
        }

        int reel = (int)request.Ordinal;
        if (request.Purpose != ReelStripGridGenerator.StopPurpose(reel) || request.ExclusiveUpperBound != _bounds[reel])
        {
            throw new InvalidOperationException("Draw request does not match the configured reel stop.");
        }

        return _stops[reel];
    }
}
