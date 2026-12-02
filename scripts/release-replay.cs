using System.Security.Cryptography;
using System.Text.Json;
using Talgha.SlotEngine;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;

// Separate processes verify the packaged DLL using a persisted private round snapshot.
var engine = new SlotEngine();
var game = GamePackageLoader.Load(File.ReadAllText(args[1]));
if (game.GambleFeature?.Module.Type != "higher-card")
{
    throw new InvalidOperationException("Expected the configured higher-card module.");
}
string checkpoint = args[2];
if (args[0] == "allocate")
{
    for (int attempt = 0; attempt < 10_000; attempt++)
    {
        var action = new RoundAction.Start(Guid.NewGuid().ToString("N"), game.Bets.AllowedTotalStakeUnits[0]);
        var spinRecording = new RecordingDrawSource(new OsRandomSource());
        var start = engine.Apply(game, null, action, spinRecording);
        if (start.State.Phase == RoundPhase.Completed) { continue; }
        var handRecording = new RecordingDrawSource(new OsRandomSource());
        var deal = engine.Apply(game, start.State, CardAction("deal"), handRecording);
        var saved = new Checkpoint(Environment.ProcessId, RoundStateSerializer.Serialize(game, deal.State),
            [new(action, spinRecording.Snapshot()), new(CardAction("deal"), handRecording.Snapshot())]);
        using (var output = new FileStream(checkpoint + ".pending", FileMode.CreateNew, FileAccess.Write))
        {
            JsonSerializer.Serialize(output, saved);
            output.Flush(flushToDisk: true);
        }
        File.Move(checkpoint + ".pending", checkpoint);
        Environment.Exit(75); // Stop with the saved hand awaiting a pick.
    }
    throw new InvalidOperationException("Could not sample an eligible spin.");
}
if (args[0] != "recover") { throw new ArgumentException("Expected allocate or recover."); }
var data = JsonSerializer.Deserialize<Checkpoint>(File.ReadAllText(checkpoint))!;
var restored = RoundStateSerializer.Deserialize(game, data.RoundArchive);
var replayed = RoundReplay.Replay(game, data.Steps);
Require(SameState(restored, replayed), "restored round and replay evidence");
var hand = GambleJson.Deserialize<GambleState>(restored.Feature!.Data);
Require(hand.Status == GambleStatus.AwaitingPick, "saved hand");
Require(GambleJson.Deserialize<HigherCardView>(engine.Present(game, restored).Feature!.Data).RevealedChoices.IsEmpty,
    "hidden choices before pick");
var pickAction = CardAction("pick", 0);
var picked = engine.Apply(game, restored, pickAction, new ReplayDrawSource([]));
Require(SameState(picked.State, engine.Apply(game, replayed, pickAction, new ReplayDrawSource([])).State), "replayed choice");
int comparison = hand.Cards[1].Rank.CompareTo(hand.Cards[0].Rank);
long expected = comparison switch { > 0 => checked(hand.AmountUnits * 2), 0 => hand.AmountUnits, _ => 0 };
var steps = data.Steps.ToList();
steps.Add(new(pickAction, []));
var terminal = picked;
if (terminal.State.Phase != RoundPhase.Completed)
{
    terminal = engine.Apply(game, terminal.State, CardAction("collect"), new ReplayDrawSource([]));
    steps.Add(new(CardAction("collect"), []));
}
Require(terminal.State.FinalPayoutUnits == expected, "terminal gamble payout");
Require(SameState(terminal.State, RoundReplay.Replay(game, steps)), "complete round replay");
var firstStep = data.Steps[0];
var firstDraw = firstStep.Draws[0];
var changedDraw = firstDraw with { Value = (firstDraw.Value + 1) % firstDraw.Request.ExclusiveUpperBound };
var originalSpin = restored.Spin;
var changedSpin = engine.Apply(game, null, firstStep.Action, new ReplayDrawSource(firstStep.Draws.SetItem(0, changedDraw))).State.Spin;
Require(!originalSpin.HasSameEvidenceAs(changedSpin), "substituted reel stop");
Reject(() => RoundReplay.Replay(game, [firstStep with { Draws = firstStep.Draws.RemoveAt(0) }]));
changedDraw = firstDraw with { Request = firstDraw.Request with { Purpose = "altered-purpose" } };
Reject(() => RoundReplay.Replay(game, [firstStep with { Draws = firstStep.Draws.SetItem(0, changedDraw) }]));
Reject(() => RoundReplay.Replay(game, [firstStep, data.Steps[1] with { Draws = data.Steps[1].Draws.RemoveAt(0) }]));

// Repeat ties through the configured module until its attempt limit completes the round.
var ready = engine.Apply(game, null, firstStep.Action, new ReplayDrawSource(firstStep.Draws));
var tie = ready;
while (tie.State.Phase != RoundPhase.Completed)
{
    var dealt = engine.Apply(game, tie.State, CardAction("deal"), new FixedHandSource(12));
    tie = engine.Apply(game, dealt.State, CardAction("pick", 0), new ReplayDrawSource([]));
    var view = GambleJson.Deserialize<HigherCardView>(tie.View.Feature!.Data);
    Require(view.LastOutcome == GambleOutcome.Tied && view.AmountUnits == ready.State.PendingPayoutUnits, "tie accounting");
}
Require(tie.State.FinalPayoutUnits == ready.State.PendingPayoutUnits, "terminal tie");
Reject(() => engine.Apply(game, tie.State, CardAction("deal"), new ReplayDrawSource([])));

Console.WriteLine(JsonSerializer.Serialize(new
{
    releaseVerifiedAtUtc = DateTimeOffset.UtcNow,
    source = "OS RandomNumberGenerator.GetInt32 in file-checkpoint verification host",
    allocationPid = data.AllocationPid,
    recoveryPid = Environment.ProcessId,
    game.GameId,
    game.Fingerprint,
    originalSpin.EngineBuildId,
    originalSpin.EngineVersion,
    spinDraws = data.Steps[0].Draws.Length,
    handDraws = data.Steps[1].Draws.Length,
    spinPayoutUnits = originalSpin.TotalPayoutUnits,
    lastOutcome = GambleJson.Deserialize<HigherCardView>(picked.View.Feature!.Data).LastOutcome,
    terminalPayoutUnits = terminal.State.FinalPayoutUnits,
    fixedTieAttempts = GambleJson.Deserialize<HigherCardView>(tie.View.Feature!.Data).AttemptsUsed,
    fixedTiePayoutUnits = tie.State.FinalPayoutUnits,
    passed = true
}, new JsonSerializerOptions { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } }));

bool SameState(RoundState first, RoundState second) =>
    RoundStateSerializer.Serialize(game, first) == RoundStateSerializer.Serialize(game, second);
static RoundAction CardAction(string kind, int? index = null) => RoundAction.PlayGamble.From(new HigherCardAction(kind, index));
static void Require(bool condition, string check)
{
    if (!condition) { throw new InvalidOperationException("Release replay failed at " + check); }
}
static void Reject(Action action)
{
    try { action(); }
    catch (InvalidOperationException) { return; }
    throw new InvalidOperationException("Expected missing or inconsistent evidence/action to fail.");
}
internal sealed record Checkpoint(int AllocationPid, string RoundArchive, RoundReplayStep[] Steps);
internal sealed class OsRandomSource : IRandomDrawSource
{
    public int Next(DrawRequest request) => RandomNumberGenerator.GetInt32(request.ExclusiveUpperBound);
}
internal sealed class FixedHandSource(int firstChoiceOffset) : IRandomDrawSource
{
    private int _position;
    public int Next(DrawRequest request) => _position++ == 1 ? firstChoiceOffset : 0;
}
