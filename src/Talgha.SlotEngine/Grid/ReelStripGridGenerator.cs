using System.Collections.Immutable;
using System.Globalization;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Grid;

/// <summary>Builds the visible window from one stop per circular strip. Uniform draws give uniform stops.</summary>
public sealed class ReelStripGridGenerator : IGridGenerator, IGameRulesValidator
{
    public string ConfigurationKey => "uniform-reel-stops-v1";
    public void Validate(GameDefinition game) => ValidateRules(game.ValidationContext);
    public void ValidateRules(GameValidationContext rules)
    {
    }

    public GeneratedGrid Generate(GameDefinition game, DrawSequence draws)
    {
        var cells = new List<SymbolInstance>();
        var stops = ImmutableArray.CreateBuilder<int>();
        for (int reel = 0; reel < game.ReelCount; reel++)
        {
            int index = draws.Next(StopPurpose(reel), game.Reels[reel].Length);
            stops.Add(index);
            for (int row = 0; row < game.VisibleRows; row++)
            {
                cells.Add(new SymbolInstance(cells.Count, game.Reels[reel][index]));
                index++;
                if (index == game.Reels[reel].Length)
                {
                    index = 0;
                }
            }
        }
        return new GeneratedGrid(new SymbolBoard(game.ReelCount, game.VisibleRows, cells), stops.ToImmutable());
    }

    // Part of the v1 replay format, shared with hosts supplying explicit reel stops.
    internal static string StopPurpose(int reel) => string.Create(CultureInfo.InvariantCulture, $"initial/reel/{reel}");
}
