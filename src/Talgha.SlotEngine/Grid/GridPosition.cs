using System.Text.Json.Serialization;

namespace Talgha.SlotEngine.Grid;

/// <summary>Zero-based reel and row coordinates; rows increase from top to bottom.</summary>
public readonly record struct GridPosition
{
    public GridPosition(int Reel, int Row)
    {
        this.Reel = Reel;
        this.Row = Row;
    }

    [JsonRequired]
    public int Reel
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value, nameof(Reel));
            field = value;
        }
    }

    [JsonRequired]
    public int Row
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value, nameof(Row));
            field = value;
        }
    }

    public void Deconstruct(out int Reel, out int Row) => (Reel, Row) = (this.Reel, this.Row);
}
