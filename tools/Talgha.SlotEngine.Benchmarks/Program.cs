using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Spins;
using Talgha.SlotEngine.Benchmarks;

if (args.Length > 0)
{
    if (args.Length != 2 || args[0] != "--round-recording")
    {
        throw new ArgumentException("Usage: benchmarks [--round-recording output.json]");
    }
    RoundRecordingBenchmark.Run(args[1]);
    return;
}

// Run the same fixed boards for each configuration. Setup and digesting are outside the timed loop.
const int boardCount = 256;
const int passesPerSample = 16;
var package = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GinAndSunriseGame.json"));
var engine = new Talgha.SlotEngine.SlotEngine();
var request = new SpinRequest("benchmark", 400);

Measure("Exact lines", ["wilds", "expandingWilds", "scatters"]);
Measure("Ordinary wilds", ["expandingWilds", "scatters"]);
Measure("Expanding wilds", ["scatters"]);
Measure("Scatters only", ["wilds", "expandingWilds"]);
Measure("GinAndSunrise", []);

void Measure(string name, string[] omittedFeatures)
{
    var settings = JsonNode.Parse(package)!.AsObject();
    foreach (string feature in omittedFeatures)
    {
        settings.Remove(feature);
    }
    var game = GamePackageLoader.Load(settings.ToJsonString());
    var random = new Random(12345);
    var draws = new FixedReelStops[boardCount];
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    for (int i = 0; i < draws.Length; i++)
    {
        int[] stops = i == 0 ? [16, 22, 42, 19, 5] : game.Reels.Select(reel => random.Next(reel.Length)).ToArray();
        draws[i] = new FixedReelStops(game, stops);
        var result = engine.Evaluate(game, request, draws[i]);
        // Build identity changes on recompilation. Compare all math, evidence and configuration fields.
        var evidence = JsonNode.Parse(SpinResultSerializer.Serialize(result))!.AsObject();
        evidence.Remove("EngineBuildId");
        evidence.Remove("EngineVersion");
        hash.AppendData(Encoding.UTF8.GetBytes(evidence.ToJsonString()));
    }

    RunSample();
    var times = new double[5];
    var allocations = new long[times.Length];
    int spins = boardCount * passesPerSample;
    for (int i = 0; i < times.Length; i++)
    {
        long startBytes = GC.GetAllocatedBytesForCurrentThread();
        long startTime = Stopwatch.GetTimestamp();
        RunSample();
        times[i] = Stopwatch.GetElapsedTime(startTime).TotalMicroseconds / spins;
        allocations[i] = (GC.GetAllocatedBytesForCurrentThread() - startBytes) / spins;
    }
    Array.Sort(times);
    Array.Sort(allocations);
    Console.WriteLine($"{name,-16} {times[2],8:F2} us/spin {allocations[2],8} B/spin  {Convert.ToHexString(hash.GetHashAndReset())}");

    void RunSample()
    {
        for (int pass = 0; pass < passesPerSample; pass++)
        {
            foreach (var source in draws)
            {
                engine.Evaluate(game, request, source);
            }
        }
    }
}
