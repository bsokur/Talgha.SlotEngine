using Talgha.SlotEngine.Samples;

namespace Talgha.SlotEngine.Simulator.Commands;

internal static class SimulatorApplication
{
    internal static void Run(string[] args, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = SimulationOptions.Parse(args);
        if (options.Command == "tutorial")
        {
            TutorialExample.Run(GamePackageFiles.PathFor(options.PackagePath, "GinAndSunriseGame.json"), options.Stake);
        }
        else
        {
            GameSimulation.Run(options, cancellationToken);
        }
    }
}
