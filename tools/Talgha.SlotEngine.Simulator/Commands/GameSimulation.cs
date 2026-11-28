using System.Diagnostics;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Simulator.Randomness;
using Talgha.SlotEngine.Simulator.Replay;
using Talgha.SlotEngine.Simulator.Reporting;
using Talgha.SlotEngine.Simulator.Statistics;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Simulator.Commands;

internal static class GameSimulation
{
    internal static void Run(SimulationOptions options, CancellationToken cancellationToken = default)
    {
        var game = GamePackageFiles.Load(options.PackagePath, "GinAndSunriseGame.json");
        long stake = options.Stake ?? game.Bets.AllowedTotalStakeUnits[0];
        var engine = new SlotEngine();
        var timer = Stopwatch.StartNew();
        var statistics = options.Command switch
        {
            "enumerate" => Enumerate(game, stake, options.MaxCombinations, cancellationToken),
            "demo" => RunDemo(game, engine, stake, options, cancellationToken),
            _ => Simulate(game, engine, stake, options, cancellationToken)
        };

        timer.Stop();
        cancellationToken.ThrowIfCancellationRequested();
        GameReport.PrintSummary(
            game: game,
            statistics: statistics,
            stake: stake,
            elapsed: timer.Elapsed,
            command: options.Command,
            seed: options.Seed);
    }

    private static SpinStatistics RunDemo(
        GameDefinition game,
        SlotEngine engine,
        long stake,
        SimulationOptions options,
        CancellationToken cancellationToken)
    {
        var request = new SpinRequest("demo", stake);
        int[] stops = options.PackagePath is null ? [16, 22, 42, 19, 5] : new int[game.ReelCount];
        var recording = new RecordingDrawSource(new FixedReelStops(game, stops));
        var result = engine.Evaluate(game, request, recording);
        var verification = ReplayVerifier.Verify(
            engine: engine,
            game: game,
            recording: recording,
            replayResults: [(request, result)],
            cancellationToken: cancellationToken);
        GameReport.PrintReplayVerification(verification);
        GameReport.PrintSpin(result);
        var statistics = new SpinStatistics();
        statistics.Observe(result);
        return statistics;
    }

    private static SpinStatistics Simulate(
        GameDefinition game,
        SlotEngine engine,
        long stake,
        SimulationOptions options,
        CancellationToken cancellationToken)
    {
        var statistics = new SpinStatistics();
        var source = new OfflineRandomSource(options.Seed);
        for (int observation = 0; observation < options.Count; observation++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var request = new SpinRequest($"spin-{observation}", stake);
            statistics.Observe(engine.Evaluate(game, request, source));
        }
        return statistics;
    }

    internal static SpinStatistics Enumerate(
        GameDefinition game,
        long? stake = null,
        int maxCombinations = SimulationOptions.DefaultMaxCombinations,
        CancellationToken cancellationToken = default)
    {
        long combinations = CountCombinations(game, maxCombinations);
        var statistics = new SpinStatistics();
        var engine = new SlotEngine();
        var stops = new int[game.ReelCount];
        long totalStake = stake ?? game.Bets.AllowedTotalStakeUnits[0];
        for (long observation = 0; observation < combinations; observation++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var request = new SpinRequest($"enumeration-{observation}", totalStake);
            var draws = new FixedReelStops(game, stops);
            var result = engine.Evaluate(game, request, draws);
            statistics.Observe(result);
            AdvanceReelStops(game, stops);
        }

        return statistics;
    }

    private static long CountCombinations(GameDefinition game, int maxCombinations)
    {
        if (maxCombinations <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxCombinations));
        }

        long combinations = 1;
        foreach (var reel in game.Reels)
        {
            if (combinations > maxCombinations / reel.Length)
            {
                throw new ArgumentException(
                    $"Game has more than {maxCombinations} initial-stop combinations. " +
                    "Increase --max-combinations for a larger exact enumeration.",
                    nameof(game));
            }

            combinations *= reel.Length;
        }
        return combinations;
    }

    private static void AdvanceReelStops(GameDefinition game, int[] stops)
    {
        // The rightmost reel advances first; a completed strip carries into the previous reel.
        for (int reel = stops.Length - 1; reel >= 0; reel--)
        {
            if (++stops[reel] < game.Reels[reel].Length)
            {
                break;
            }

            stops[reel] = 0;
        }
    }
}
