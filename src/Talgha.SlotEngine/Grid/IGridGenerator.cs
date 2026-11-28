using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Grid;

/// <summary>Creates a board with unique cell identities and reports one initial stop per reel.</summary>
public interface IGridGenerator : IGameComponent
{
    GeneratedGrid Generate(GameDefinition game, DrawSequence draws);
}
