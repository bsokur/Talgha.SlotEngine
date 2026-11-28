using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Talgha.SlotEngine;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Spins;
using Talgha.SlotEngine.ReleaseMath;

// Run against a frozen Release DLL. Each partition visits a disjoint interval of the
// same mixed-radix reel-stop space as the interactive simulator's "enumerate" command.
if (args.Length is < 3 or > 4)
{
    Console.Error.WriteLine("Usage: Talgha.SlotEngine.ReleaseMath GAME.json INDEPENDENT-MEAN.json REPORT.json [workers]");
    return 2;
}

byte[] package = File.ReadAllBytes(args[0]);
using var packageJson = JsonDocument.Parse(package);
var game = GamePackageLoader.Load(packageJson.RootElement.GetRawText());
using var audit = JsonDocument.Parse(File.ReadAllBytes(args[1]));
var reference = audit.RootElement;
IndependentReference.ValidatePackage(packageJson.RootElement, reference);
long stake = game.Bets.AllowedTotalStakeUnits[0];
int[] lengths = game.Reels.Select(reel => reel.Length).ToArray();
long combinations = lengths.Aggregate(1L, (product, length) => checked(product * length));
if (reference.GetProperty("gameId").GetString() != game.GameId
    || reference.GetProperty("mathVersion").GetString() != game.MathVersion
    || reference.GetProperty("stopCombinations").GetInt64() != combinations)
{
    throw new InvalidDataException("The independent audit must identify the selected release and stop space.");
}

int workers = args.Length == 4 ? int.Parse(args[3], CultureInfo.InvariantCulture) : Math.Max(1, Environment.ProcessorCount / 2);
ArgumentOutOfRangeException.ThrowIfLessThan(workers, 1);
var engine = new SlotEngine();
var histogram = new SortedDictionary<long, long>();
long max = -1, witness = -1, processed = 0;
var timer = Stopwatch.StartNew();
var gate = new object();
long chunkSize = Math.Min(1_000_000L, Math.Max(1L, combinations / workers));
long partitions = (combinations + chunkSize - 1) / chunkSize;
Parallel.For(0L, partitions, new ParallelOptions { MaxDegreeOfParallelism = workers }, partition =>
{
    long first = partition * chunkSize;
    long end = Math.Min(combinations, first + chunkSize);
    int[] stops = StopsAt(first);
    var local = new Dictionary<long, long>();
    long localMax = -1, localWitness = -1;
    for (long ordinal = first; ordinal < end; ordinal++)
    {
        var result = engine.Evaluate(game, new SpinRequest($"enumeration-{ordinal}", stake), new FixedReelStops(game, stops));
        long payout = result.TotalPayoutUnits;
        local[payout] = local.GetValueOrDefault(payout) + 1;
        if (payout > localMax)
        {
            localMax = payout;
            localWitness = ordinal;
        }
        for (int reel = stops.Length - 1; reel >= 0; reel--)
        {
            if (++stops[reel] < lengths[reel])
            {
                break;
            }
            stops[reel] = 0;
        }
    }
    lock (gate)
    {
        foreach (var pair in local)
        {
            histogram[pair.Key] = histogram.GetValueOrDefault(pair.Key) + pair.Value;
        }
        if (localMax > max || (localMax == max && localWitness < witness))
        {
            max = localMax;
            witness = localWitness;
        }
        processed += end - first;
        Console.WriteLine($"{processed:N0}/{combinations:N0} stops in {timer.Elapsed.TotalSeconds:F1}s");
    }
});

if (histogram.Values.Sum() != combinations)
{
    throw new InvalidDataException("Payout frequencies must sum to the full reel-stop space.");
}
BigInteger count = combinations;
BigInteger totalStake = count * stake;
BigInteger total = histogram.Aggregate(BigInteger.Zero, (sum, p) => sum + (BigInteger)p.Key * p.Value);
BigInteger sumSquares = histogram.Aggregate(BigInteger.Zero, (sum, p) => sum + (BigInteger)p.Key * p.Key * p.Value);
string rtp = Fraction(total, totalStake);
if (rtp != reference.GetProperty("rtpFraction").GetString())
{
    throw new InvalidDataException($"Exhaustive payout fraction {rtp} differs from the independent math audit.");
}

long hits = combinations - histogram.GetValueOrDefault(0L);
BigInteger varianceNumerator = count * sumSquares - total * total;
BigInteger varianceDenominator = totalStake * totalStake;
int[] maxStops = StopsAt(witness);
var maxByStake = new Dictionary<long, long>();
foreach (long allowedStake in game.Bets.AllowedTotalStakeUnits)
{
    var observed = engine.Evaluate(game, new SpinRequest($"max-{allowedStake}", allowedStake), new FixedReelStops(game, maxStops));
    if ((BigInteger)observed.TotalPayoutUnits * stake != (BigInteger)max * allowedStake)
    {
        throw new InvalidDataException("The maximum-win board did not scale proportionally at an allowed stake.");
    }
    maxByStake.Add(allowedStake, observed.TotalPayoutUnits);
}

var report = new
{
    game.GameId,
    game.MathVersion,
    game.Fingerprint,
    SlotEngine.EngineVersion,
    EngineBuildId = SlotEngine.BuildId,
    EngineSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(SlotEngine).Assembly.Location))),
    GameFileSha256 = Convert.ToHexString(SHA256.HashData(package)),
    PackageCanonicalSha256 = PackageCanonicalHash.Compute(packageJson.RootElement),
    IndependentReferenceSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(args[1]))),
    Scope = "Base spin; all equally likely reel stops through the Release engine at the minimum allowed stake.",
    StakeUnits = stake,
    StopCombinations = combinations,
    PayingSpins = hits,
    HitRateFraction = Fraction(hits, count),
    HitRatePercent = 100.0 * hits / combinations,
    TotalStakeUnits = totalStake.ToString(),
    TotalPayoutUnits = total.ToString(),
    SumSquaredPayoutUnits = sumSquares.ToString(),
    RtpFraction = rtp,
    RtpPercent = 100.0 * (double)total / (double)totalStake,
    PopulationVarianceInStakeMultiplesSquared = Fraction(varianceNumerator, varianceDenominator),
    PopulationStandardDeviationInStakeMultiples = Math.Sqrt((double)varianceNumerator / (double)varianceDenominator),
    MaximumPayoutUnits = max,
    MaximumWinStopCount = histogram[max],
    MaximumWinStops = maxStops,
    MaximumWinBoardPayoutUnitsByStake = maxByStake,
    PayoutUnitsToStopCount = histogram
};
string destination = Path.GetFullPath(args[2]);
Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
string reportJson = JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerOptions.Default) { WriteIndented = true });
File.WriteAllText(destination + ".tmp", reportJson + Environment.NewLine);
File.Move(destination + ".tmp", destination, overwrite: true);
Console.WriteLine($"Verified {combinations:N0} spins. RTP {rtp}, max {max} at stake {stake}. Report: {destination}");
return 0;

int[] StopsAt(long ordinal)
{
    int[] stops = new int[lengths.Length];
    for (int reel = stops.Length - 1; reel >= 0; reel--)
    {
        stops[reel] = (int)(ordinal % lengths[reel]);
        ordinal /= lengths[reel];
    }
    return stops;
}

static string Fraction(BigInteger numerator, BigInteger denominator)
{
    BigInteger divisor = BigInteger.GreatestCommonDivisor(numerator, denominator);
    return $"{numerator / divisor}/{denominator / divisor}";
}
