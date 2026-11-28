namespace Talgha.SlotEngine.Randomness;

/// <summary>Assigns increasing ordinals to draw requests and rejects values outside their requested bounds.</summary>
public sealed class DrawSequence
{
    private readonly IRandomDrawSource _source;

    public DrawSequence(string evaluationId, IRandomDrawSource source, long nextOrdinal = 0)
    {
        IdentityText.Require(evaluationId, nameof(evaluationId));
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(nextOrdinal);

        EvaluationId = evaluationId;
        _source = source;
        NextOrdinal = nextOrdinal;
    }

    public string EvaluationId { get; }
    public long NextOrdinal { get; private set; }

    /// <summary>Requests an integer in [0, upperBound), validates the result, and advances the ordinal after a successful draw.</summary>
    /// <exception cref="OverflowException">The next ordinal cannot be represented; no draw is requested.</exception>
    public int Next(string purpose, int upperBound)
    {
        var request = new DrawRequest(
            EvaluationId: EvaluationId,
            Ordinal: NextOrdinal,
            Purpose: purpose,
            ExclusiveUpperBound: upperBound);
        DrawRequest.Validate(request);
        long nextOrdinal = checked(NextOrdinal + 1);
        int value = _source.Next(request);
        if (value < 0 || value >= upperBound)
        {
            throw new InvalidOperationException($"Draw {NextOrdinal} is outside its requested range.");
        }

        NextOrdinal = nextOrdinal;
        return value;
    }
}
