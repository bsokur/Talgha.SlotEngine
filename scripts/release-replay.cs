using System.Security.Cryptography;
using System.Text.Json;
using Talgha.SlotEngine;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Spins;

// Invoked in separate processes by verify-release-replay.ps1 against the packaged DLL.
var engine = new SlotEngine();
var game = GamePackageLoader.Load(File.ReadAllText(args[1]));
var gamble = new HigherCardGamble(game.GambleRules ?? throw new InvalidOperationException("Expected higher-card rules."));
string checkpoint = args[2];
if (args[0] == "allocate")
{
    // Choose an eligible spin for this verification. Each draw of each spin uses the OS provider.
    for (int i = 0; i < 10_000; i++)
    {
        var draws = new RecordingDrawSource(new OsRandomSource());
        var request = new SpinRequest(Guid.NewGuid().ToString("N"), game.Bets.AllowedTotalStakeUnits[0]);
        var spin = engine.Evaluate(game, request, draws);
        if (!gamble.CanOffer(spin.TotalPayoutUnits))
        {
            continue;
        }

        var dealDraws = new RecordingDrawSource(new OsRandomSource());
        var pendingHand = gamble.Deal(gamble.Create("release-hand", request.EvaluationId, spin.TotalPayoutUnits), dealDraws);
        var saved = new Checkpoint(Environment.ProcessId, request, SpinResultSerializer.Serialize(spin),
            draws.Snapshot().ToArray(), pendingHand, dealDraws.Snapshot().ToArray());
        using (var output = new FileStream(checkpoint + ".pending", FileMode.CreateNew, FileAccess.Write))
        {
            JsonSerializer.Serialize(output, saved);
            output.Flush(flushToDisk: true);
        }
        File.Move(checkpoint + ".pending", checkpoint);
        Environment.Exit(75); // Deliberately stop after the checkpoint, with the hand still awaiting a pick.
    }
    throw new InvalidOperationException("Could not sample an eligible spin.");
}

if (args[0] != "recover")
{
    throw new ArgumentException("Expected allocate or recover.");
}
var data = JsonSerializer.Deserialize<Checkpoint>(File.ReadAllText(checkpoint))!;
var original = SpinResultSerializer.DeserializeTrusted(data.SpinArchive);
var replay = new RecordingDrawSource(new ReplayDrawSource(data.SpinDraws));
var repeated = engine.Evaluate(game, data.Request, replay);
Require(original.HasSameEvidenceAs(repeated) && repeated.GameFingerprint == game.Fingerprint, "spin evidence or identity");
Require(replay.Snapshot().Length == data.SpinDraws.Length, "unconsumed spin draws");

var ready = gamble.Create(data.Hand.GambleId, repeated.EvaluationId, repeated.TotalPayoutUnits);
var dealReplay = new RecordingDrawSource(new ReplayDrawSource(data.HandDraws));
var hand = gamble.Deal(ready, dealReplay);
gamble.ValidateState(data.Hand);
Require(dealReplay.Snapshot().Length == data.HandDraws.Length, "unconsumed hand draws");
Require(hand.Status == GambleStatus.AwaitingPick && SameState(data.Hand, hand), "saved hand");
var picked = gamble.Pick(data.Hand, 0);
Require(SameState(picked, gamble.Pick(hand, 0)), "replayed choice");
int comparison = hand.Cards[1].Rank.CompareTo(hand.Cards[0].Rank);
long expected = comparison switch { > 0 => checked(ready.AmountUnits * 2), 0 => ready.AmountUnits, _ => 0 };
var terminal = picked.Status == GambleStatus.Ready ? gamble.Collect(picked) : picked;
Require(terminal.AmountUnits == expected && terminal.Status == (expected == 0 ? GambleStatus.Lost : GambleStatus.Collected),
    "terminal gamble payout");
gamble.ValidateState(terminal);

var changed = data.SpinDraws.ToArray();
var first = changed[0];
changed[0] = first with { Value = (first.Value + 1) % first.Request.ExclusiveUpperBound };
Require(!original.HasSameEvidenceAs(engine.Evaluate(game, data.Request, new ReplayDrawSource(changed))), "substituted reel stop");
Reject(() => engine.Evaluate(game, data.Request, new ReplayDrawSource(data.SpinDraws.Skip(1))));
changed[0] = first with { Request = first.Request with { Purpose = "altered-purpose" } };
Reject(() => engine.Evaluate(game, data.Request, new ReplayDrawSource(changed)));
Reject(() => gamble.Deal(ready, new ReplayDrawSource(data.HandDraws.Skip(1))));

// Exercise a tie through the final permitted attempt, independently of the random hand's outcome.
var tie = gamble.Create("tie-at-limit", "fixed-accounting-vector", 100);
for (int attempt = 1; attempt <= gamble.Rules.MaximumAttempts; attempt++)
{
    // Dealer and first choice both rank two, in different suits.
    tie = gamble.Pick(gamble.Deal(tie, FixedHandDraws(tie, firstChoiceOffset: 12)), 0);
    Require(tie.LastOutcome == GambleOutcome.Tied && tie.AttemptsUsed == attempt && tie.AmountUnits == 100, "tie accounting");
}
Require(tie.Status == GambleStatus.Collected, "terminal tie");
Reject(() => gamble.Deal(tie, new ReplayDrawSource([])));

var atLimit = gamble.Create("win-at-limit", "fixed-accounting-vector", gamble.Rules.MaximumPayoutUnits / 2);
var winningHand = gamble.Deal(atLimit, FixedHandDraws(atLimit, firstChoiceOffset: 0));
var paidAtLimit = gamble.Pick(winningHand, 0);
Require(paidAtLimit.Status == GambleStatus.Collected && paidAtLimit.AmountUnits == 2 * atLimit.AmountUnits, "payout ceiling");
Reject(() => gamble.Deal(paidAtLimit, new ReplayDrawSource([])));

Console.WriteLine(JsonSerializer.Serialize(new
{
    releaseVerifiedAtUtc = DateTimeOffset.UtcNow,
    source = "OS RandomNumberGenerator.GetInt32 in file-checkpoint verification host",
    allocationPid = data.AllocationPid,
    recoveryPid = Environment.ProcessId,
    game.GameId,
    game.Fingerprint,
    original.EngineBuildId,
    original.EngineVersion,
    spinDraws = data.SpinDraws.Length,
    handDraws = data.HandDraws.Length,
    spinPayoutUnits = original.TotalPayoutUnits,
    picked.LastOutcome,
    terminalPayoutUnits = terminal.AmountUnits,
    fixedTieAttempts = tie.AttemptsUsed,
    fixedTiePayoutUnits = tie.AmountUnits,
    fixedCeilingWinUnits = paidAtLimit.AmountUnits,
    passed = true
}, new JsonSerializerOptions { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } }));

ReplayDrawSource FixedHandDraws(GambleState state, int firstChoiceOffset)
{
    int attempt = state.AttemptsUsed + 1;
    var draws = Enumerable.Range(0, 5).Select(card => new RecordedDraw(
        new DrawRequest($"gamble/{state.GambleId}", (attempt - 1L) * 5 + card,
            FormattableString.Invariant($"{gamble.Rules.Version}/attempt/{attempt}/card/{card}"), 52 - card),
        card == 1 ? firstChoiceOffset : 0));
    return new ReplayDrawSource(draws);
}

static bool SameState(GambleState first, GambleState second) =>
    JsonSerializer.Serialize(first) == JsonSerializer.Serialize(second);

static void Require(bool condition, string check)
{
    if (!condition)
    {
        throw new InvalidOperationException("Release replay failed at " + check);
    }
}

static void Reject(Action action)
{
    try
    {
        action();
    }
    catch (InvalidOperationException)
    {
        return;
    }
    throw new InvalidOperationException("Expected missing or inconsistent evidence/action to fail.");
}

internal sealed record Checkpoint(int AllocationPid, SpinRequest Request, string SpinArchive,
    RecordedDraw[] SpinDraws, GambleState Hand, RecordedDraw[] HandDraws);

internal sealed class OsRandomSource : IRandomDrawSource
{
    public int Next(DrawRequest request) => RandomNumberGenerator.GetInt32(request.ExclusiveUpperBound);
}
