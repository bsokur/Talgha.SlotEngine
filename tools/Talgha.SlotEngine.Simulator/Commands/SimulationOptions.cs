namespace Talgha.SlotEngine.Simulator.Commands;

internal sealed record SimulationOptions(
    string Command,
    string? PackagePath = null,
    int Count = 100_000,
    int Seed = 12345,
    long? Stake = null,
    int MaxCombinations = SimulationOptions.DefaultMaxCombinations)
{
    internal const int DefaultMaxCombinations = 1_000_000;
    private const string Usage =
        "demo [package.json], simulate [count] [seed] [package.json], " +
        "enumerate [package.json] [--max-combinations N], or tutorial [package.json]; all accept --stake N";

    internal static SimulationOptions Parse(string[] args)
    {
        string command = args.FirstOrDefault() ?? "demo";
        if (command is not ("demo" or "simulate" or "enumerate" or "tutorial"))
        {
            throw new ArgumentException($"Use {Usage}.");
        }

        var arguments = CommandArguments.Parse(
            args.Skip(1),
            command == "enumerate" ? ["--stake", "--max-combinations"] : ["--stake"]);
        arguments.RequireMaximumPositionals(command == "simulate" ? 3 : 1, Usage);
        var positionals = arguments.Positionals;
        return new SimulationOptions(
            Command: command,
            PackagePath: command == "simulate"
                ? positionals.ElementAtOrDefault(2)
                : positionals.FirstOrDefault(),
            Count: command == "simulate" && positionals.Count > 0
                ? CommandArguments.PositiveInteger(positionals[0], "count")
                : 100_000,
            Seed: command == "simulate" && positionals.Count > 1
                ? CommandArguments.Integer(positionals[1], "seed")
                : 12345,
            Stake: arguments.LongOption("--stake", 0) is var stake && stake > 0 ? stake : null,
            MaxCombinations: arguments.Option("--max-combinations", DefaultMaxCombinations));
    }
}
