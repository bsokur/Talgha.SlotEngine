using System.Collections.Immutable;

namespace Talgha.SlotEngine.Randomness;

/// <summary>
/// Supplies only the captured draw requests and values. Evaluation ID, ordinal, purpose, and bound
/// must match the recording exactly. Missing or mismatched requests fail without allocating fresh draws.
/// </summary>
public sealed class ReplayDrawSource : IRandomDrawSource
{
    private readonly ImmutableDictionary<(string, long), RecordedDraw> _draws;
    /// <summary>Captures valid recorded draws indexed by evaluation ID and ordinal; duplicate identities are rejected.</summary>
    public ReplayDrawSource(IEnumerable<RecordedDraw> draws)
    {
        ArgumentNullException.ThrowIfNull(draws);
        var captured = ImmutableDictionary.CreateBuilder<(string, long), RecordedDraw>();
        foreach (var draw in draws)
        {
            ArgumentNullException.ThrowIfNull(draw);
            DrawRequest.Validate(draw.Request);
            if (draw.Value < 0 || draw.Value >= draw.Request.ExclusiveUpperBound)
            {
                throw new ArgumentException("Invalid recorded draw value.", nameof(draws));
            }

            if (!captured.TryAdd((draw.Request.EvaluationId, draw.Request.Ordinal), draw))
            {
                throw new ArgumentException("A draw identity appears more than once in the transcript.", nameof(draws));
            }
        }

        _draws = captured.ToImmutable();
    }
    public int Next(DrawRequest request)
    {
        DrawRequest.Validate(request);
        if (!_draws.TryGetValue((request.EvaluationId, request.Ordinal), out var draw)
            || draw.Request != request)
        {
            throw new InvalidOperationException($"Missing or mismatched replay draw {request.Ordinal}.");
        }

        return draw.Value;
    }
}
