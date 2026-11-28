using System.Text.Json.Serialization;
using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Grid;

/// <summary>A symbol with a cell identity shared by the original and evaluated board.</summary>
/// <param name="Id">Non-negative evaluation-local cell identity, retained during wild expansion.</param>
/// <param name="Symbol">Game-scoped symbol identifier.</param>
public sealed record SymbolInstance(
    [property: JsonRequired] long Id,
    [property: JsonRequired] SymbolId Symbol);
