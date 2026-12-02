# Host integration

Load the game package once and retain that immutable definition for subsequent spins. The host chooses integer accounting units, supplies an allowed total stake and a unique evaluation ID, and owns wallet debits and credits.

The proposed production service is specified separately in the [runtime integration contract](runtime/integration-contract.md).

For complete gameplay through one engine entry point, use the implemented [round engine](rounds.md). It owns spin-to-gamble eligibility, action routing, visibility, and completion. The examples below retain the standalone spin API for callers needing individual calculations.

## Packaged tutorial

Copy `samples/TutorialExample.cs` and a JSON game package from the NuGet package into your console application. The following complete program calls the tutorial. Pass the JSON path as its first argument.

```csharp
using Talgha.SlotEngine.Samples;

TutorialExample.Run(args[0]);
```

The tutorial uses fixed stops for a predictable example. It records the draws, serializes the complete result, and recomputes the outcome from the draw transcript.

## Record and verify a complete spin

This complete example needs only the library and a JSON path. The production host should replace fixed stops with its approved `IRandomDrawSource`.

```csharp
using Talgha.SlotEngine;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Spins;

var game = GamePackageLoader.Load(File.ReadAllText(args[0]));
ISlotEngine engine = new SlotEngine();
var request = new SpinRequest("example-1", game.Bets.AllowedTotalStakeUnits[0]);
var recording = new RecordingDrawSource(new FixedReelStops(game, new int[game.ReelCount]));

var result = engine.Evaluate(game, request, recording);
string archivedJson = SpinResultSerializer.Serialize(result);
var archived = SpinResultSerializer.DeserializeTrusted(archivedJson);
var replay = new ReplayDrawSource(recording.Snapshot());
var repeated = engine.Evaluate(game, request, replay);

if (!archived.HasSameEvidenceAs(repeated))
{
    throw new InvalidOperationException("Replay mismatch.");
}

Console.WriteLine($"Payout: {result.TotalPayoutUnits}");
Console.WriteLine("Archive and replay verified.");
```

## Host responsibilities

An `IRandomDrawSource.Next(DrawRequest)` must return an integer from zero up to, but excluding, `ExclusiveUpperBound`. Draw requests contain the evaluation ID, ordinal, and purpose. Gin & Sunrise consumes exactly five draws. Seeded `System.Random` in the simulator is an offline experiment source.

Persist the exact package, fingerprint, request, draw transcript, engine and rules versions, and completed result when later replay is required. A result hash is identity, not authentication. Use authenticated storage or an equivalent integrity control for records supplied to settlement.

Reserve/debit stake and credit payout through your host's durable, idempotent transaction flow. Retrying an already-settled evaluation ID must not produce a second credit. The engine has no account balance or transaction database.

`RawPayoutUnits` is the sum of the itemized awards, while `TotalPayoutUnits` is payable after any configured cap. The [results guide](results.md) explains reconciliation. Each call returns one completed spin.

## Package identity

The current engine uses `schemaVersion: 1`, `profile: "slot-engine-v1"`, and a `scatters` array for independent cash-award rules. Use `Apply` for complete rounds, or `Evaluate` and `SpinResultSerializer` for standalone calculations.

## Optional higher-card gamble

The [higher-card calculator](higher-card-gamble.md) implements the mathematics used by `HigherCardModule`. Configure it through `gambleFeature` with round rules. `SlotEngine.Evaluate` calculates only the spin; use `Apply` for feature progression.

For engine-owned composition, opt in to round rules and submit `RoundAction` values to `SlotEngine.Apply`. Save each returned private state and the host's draw records before exposing its public view. `Apply` uses the host's source directly without automatic recording; tests and tools can explicitly supply a `RecordingDrawSource`. Use `RoundStateSerializer` for strict snapshot restoration and `RoundReplay` for action/draw verification. `FinalPayoutUnits` is the complete entitlement, not a second award to add to the base spin. Payment status and exactly-once financial effects remain outside the engine. See [complete rounds](rounds.md) for the API and a calculation example.
