using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Simulator.Replay;
using Talgha.SlotEngine.Simulator.Statistics;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Simulator.Reporting;

internal static class GameReport
{
    internal static void PrintReplayVerification(ReplayVerificationSummary summary) =>
        Console.WriteLine($"Replay verified: {summary.EvaluationCount} evaluations; {summary.RecordedDrawCount} recorded draws.");

    internal static void PrintSummary(
        GameDefinition game,
        SpinStatistics statistics,
        long stake,
        TimeSpan elapsed,
        string command,
        int seed)
    {
        Console.WriteLine($"Game: {game.GameId}; math: {game.MathVersion}; fingerprint: {game.Fingerprint}");
        Console.WriteLine($"Engine: {SlotEngine.EngineVersion}; rules: {SlotEngine.RulesVersion}; build: {SlotEngine.BuildId}");
        Console.WriteLine(command == "enumerate"
            ? "Exact enumeration; independent uniform initial reel stops."
            : command == "demo" ? "Scripted initial stops; payout/stake ratio is not an RTP estimate."
            : $"Offline uniform initial stops; seed {seed}; runtime {Environment.Version}. Experimental math.");
        Console.WriteLine($"Observations: {statistics.Observations}");
        Console.WriteLine($"Stake: {statistics.TotalStake}; payout: {statistics.TotalPayout}");
        Console.WriteLine($"{(command == "demo" ? "Scripted payout/stake ratio" : "RTP")}: {statistics.RtpPercent:F6}%");
        Console.WriteLine($"Hit frequency (any payout): {statistics.HitPercent:F6}%");
        Console.WriteLine($"Line contribution before cap: {100m * statistics.LinePayout / statistics.TotalStake:F6}%");
        foreach (var scatter in statistics.ScatterPayout)
        {
            Console.WriteLine(
                $"Scatter {scatter.Key} contribution before cap: {100m * scatter.Value / statistics.TotalStake:F6}%; " +
                $"paying spins: {statistics.ScatterHits.GetValueOrDefault(scatter.Key)}");
        }

        Console.WriteLine($"Expansion frequency: {statistics.ExpansionPercent:F6}%; expanded reels: {statistics.ExpandedReels}");
        Console.WriteLine($"Cap adjustment: {statistics.CapAdjustment}; cap hits: {statistics.CapHits}");
        if (command == "simulate" && statistics.Observations > 1)
        {
            double error = Math.Sqrt(statistics.SampleVariance / statistics.Observations);
            Console.WriteLine($"Payout standard deviation: {Math.Sqrt(statistics.SampleVariance):F6}x stake");
            Console.WriteLine(
                $"Approximate 95% RTP interval: {100 * (statistics.Mean - 1.96 * error):F4}% " +
                $"to {100 * (statistics.Mean + 1.96 * error):F4}%");
        }

        Console.WriteLine(
            $"Largest observed payout: {statistics.LargestPayout}; " +
            $"configured spin limit: {game.WinLimit.MaximumPayout(stake)?.ToString() ?? "none"}");
        string[] labels = ["zero", "0-1x (exclusive)", "1-2x", "2-10x", "10-100x", "100x+"];
        for (int i = 0; i < statistics.Bands.Length; i++)
        {
            Console.WriteLine($"Payout band {labels[i]}: {statistics.Bands[i]} spins");
        }

        if (command == "enumerate")
        {
            foreach (var pair in statistics.Distribution)
            {
                Console.WriteLine($"Payout {pair.Key}: {pair.Value} outcomes");
            }
        }

        Console.WriteLine($"Processed in: {elapsed.TotalMilliseconds:F3} ms");
    }

    internal static void PrintSpin(SpinEvaluation result)
    {
        Console.WriteLine($"{result.EvaluationId}: stake {result.StakeUnits}; payout {result.TotalPayoutUnits}");
        Console.WriteLine(
            $"Stops: {string.Join(", ", result.InitialStops)}; " +
            $"expanded reels: {string.Join(", ", result.ExpandedReels)}");
        Console.WriteLine("Original board:");
        PrintGrid(result.OriginalGrid);
        Console.WriteLine("Evaluated board:");
        PrintGrid(result.EvaluatedGrid);
        Console.WriteLine(
            $"Line awards: {result.LineAwards.Length}; " +
            $"scatter awards: {result.ScatterAwards.Count(award => award.BasePayoutUnits > 0)}");
    }

    private static void PrintGrid(Talgha.SlotEngine.Grid.SymbolBoard grid)
    {
        for (int row = 0; row < grid.RowCount; row++)
        {
            Console.WriteLine(string.Join(" ", Enumerable.Range(0, grid.ReelCount).Select(reel => grid[reel, row].Symbol.Value)));
        }
    }
}
