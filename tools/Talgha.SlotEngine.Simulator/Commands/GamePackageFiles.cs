using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;

namespace Talgha.SlotEngine.Simulator.Commands;

internal static class GamePackageFiles
{
    internal static GameDefinition Load(string? path, string sampleName) =>
        GamePackageLoader.Load(File.ReadAllText(PathFor(path, sampleName)));

    internal static string PathFor(string? path, string sampleName) =>
        path ?? Path.Combine(AppContext.BaseDirectory, "Samples", sampleName);
}
