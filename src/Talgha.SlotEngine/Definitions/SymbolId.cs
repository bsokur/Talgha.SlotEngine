using System.Text.Json.Serialization;

namespace Talgha.SlotEngine.Definitions;

/// <summary>A non-negative symbol identifier scoped to a game; visual assets and display names belong to the host.</summary>
public readonly record struct SymbolId
{
    public SymbolId(int Value) => this.Value = Value;

    [JsonRequired]
    public int Value
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value, nameof(Value));
            field = value;
        }
    }

    public void Deconstruct(out int Value) => Value = this.Value;
}
