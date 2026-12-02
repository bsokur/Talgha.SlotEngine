using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;

namespace Talgha.SlotEngine.Benchmarks;

/// <summary>Identical public-API workloads that compile against both versions of RoundTransition.</summary>
internal static class RoundRecordingBenchmark
{
    private const int BoardCount = 256;
    private const int OperationsPerSample = 2048;
    private const int SampleCount = 7;

    public static void Run(string outputPath)
    {
        var game = GamePackageLoader.Load(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GinAndSunriseGame.json")));
        ISlotEngine engine = new SlotEngine();
        var random = new Random(12345);
        var spinSources = Enumerable.Range(0, BoardCount)
            .Select(_ => new FixedReelStops(game, game.Reels.Select(reel => random.Next(reel.Length)).ToArray()))
            .ToArray();
        var startActions = Enumerable.Range(0, BoardCount)
            .Select(index => new RoundAction.Start($"benchmark-{index}", 40))
            .ToArray();
        var winningStops = new FixedReelStops(game, [16, 22, 42, 19, 5]);
        var cardSource = new ZeroDrawSource();
        var dealAction = RoundAction.PlayGamble.From(new HigherCardAction("deal"));
        var pickAction = RoundAction.PlayGamble.From(new HigherCardAction("pick", 0));
        var collectAction = RoundAction.PlayGamble.From(new HigherCardAction("collect"));
        var ready = engine.Apply(game, null, startActions[0], winningStops).State;
        var dealt = engine.Apply(game, ready, dealAction, cardSource).State;
        var picked = engine.Apply(game, dealt, pickAction, cardSource).State;

        // Inputs, fixed sources, and existing round states are prepared outside all timed regions.
        var workloads = new Workload[]
        {
            new("Start (256 seeded boards)", 1, index => engine.Apply(game, null, startActions[index], spinSources[index])),
            new("Deal (five card draws)", 1, _ => engine.Apply(game, ready, dealAction, cardSource)),
            new("Pick (no draws)", 1, _ => engine.Apply(game, dealt, pickAction, cardSource)),
            new("Collect (no draws)", 1, _ => engine.Apply(game, picked, collectAction, cardSource)),
            new("Full winning round (four actions)", 4, index =>
            {
                var start = engine.Apply(game, null, startActions[index], winningStops);
                var deal = engine.Apply(game, start.State, dealAction, cardSource);
                var pick = engine.Apply(game, deal.State, pickAction, cardSource);
                return engine.Apply(game, pick.State, collectAction, cardSource);
            })
        };

        var results = new List<Measurement>();
        foreach (var workload in workloads)
        {
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            for (int index = 0; index < BoardCount; index++)
            {
                var result = workload.Execute(index);
                AddEvidence(digest, RoundStateSerializer.Serialize(game, result.State));
                AddEvidence(digest, JsonSerializer.Serialize(result.View));
            }

            RunBatch(workload);
            RunBatch(workload);
            var samples = new Sample[SampleCount];
            for (int index = 0; index < samples.Length; index++)
            {
                // Reset between samples, but include naturally occurring collections in each measurement.
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                int gen0 = GC.CollectionCount(0);
                int gen1 = GC.CollectionCount(1);
                int gen2 = GC.CollectionCount(2);
                long startBytes = GC.GetAllocatedBytesForCurrentThread();
                long startTime = Stopwatch.GetTimestamp();
                long checksum = RunBatch(workload);
                double elapsedMicroseconds = Stopwatch.GetElapsedTime(startTime).TotalMicroseconds;
                long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - startBytes;
                samples[index] = new Sample(
                    elapsedMicroseconds / OperationsPerSample,
                    (double)allocatedBytes / OperationsPerSample,
                    GC.CollectionCount(0) - gen0,
                    GC.CollectionCount(1) - gen1,
                    GC.CollectionCount(2) - gen2,
                    checksum);
            }

            results.Add(new Measurement(workload.Name, workload.ActionsPerOperation, Convert.ToHexString(digest.GetHashAndReset()), samples));
            Console.WriteLine($"{workload.Name}: {samples.Average(sample => sample.MicrosecondsPerOperation):F2} us/op; {samples[0].BytesPerOperation:F0} B/op");
        }

        var report = new
        {
            CapturedAtUtc = DateTimeOffset.UtcNow,
            Runtime = RuntimeInformation.FrameworkDescription,
            RuntimeInformation.OSDescription,
            Architecture = RuntimeInformation.ProcessArchitecture.ToString(),
            Processor = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER"),
            Environment.ProcessorCount,
            GCSettings.IsServerGC,
            TieredCompilation = Environment.GetEnvironmentVariable("DOTNET_TieredCompilation"),
            EngineBuildId = SlotEngine.BuildId,
            game.Fingerprint,
            BoardCount,
            OperationsPerSample,
            SampleCount,
            Results = results
        };
        File.WriteAllText(outputPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static long RunBatch(Workload workload)
    {
        long checksum = 0;
        for (int operation = 0; operation < OperationsPerSample; operation++)
        {
            var result = workload.Execute(operation % BoardCount);
            checksum += result.State.FinalPayoutUnits ?? result.State.PendingPayoutUnits;
            checksum += result.State.Revision;
        }
        return checksum;
    }

    private static void AddEvidence(IncrementalHash digest, string json)
    {
        var evidence = JsonNode.Parse(json)!.AsObject();
        // The binaries differ; every other private-state/public-view field must match.
        var spin = evidence["Spin"]!.AsObject();
        spin.Remove("EngineBuildId");
        spin.Remove("EngineVersion");
        digest.AppendData(Encoding.UTF8.GetBytes(evidence.ToJsonString()));
    }

    private sealed class ZeroDrawSource : IRandomDrawSource
    {
        public int Next(DrawRequest request) => 0;
    }

    private sealed record Workload(string Name, int ActionsPerOperation, Func<int, RoundTransition> Execute);
    private sealed record Measurement(string Name, int ActionsPerOperation, string EvidenceHash, Sample[] Samples);
    private sealed record Sample(double MicrosecondsPerOperation, double BytesPerOperation, int Gen0, int Gen1, int Gen2, long Checksum);
}
