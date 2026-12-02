# Complete game rounds

`SlotEngine.Apply` advances a spin and its optional gamble through one public entry point. The engine determines eligibility, allowed actions, and final payout. `SlotEngine.Evaluate` supports standalone spin calculations.

The engine retains no player sessions. The host owns private storage, authorization, request deduplication, concurrent-update protection, durable random allocation, and wallet settlement.

`Apply` uses the supplied `IRandomDrawSource` directly. It does not create a recorder, memoize requests, or return a draw transcript. Production sources must durably retain allocated draws, return the same value for repeated identical requests, and reject changes to the purpose or bound of an existing draw identity.

## Configuration

Only schema 1 and `modular-gamble-round-v2` are supported. Configure `round` and an optional `gambleFeature`; see [gamble modules](gamble-modules.md) for the complete package. Gin & Sunrise includes the higher-card module with any-win triggering and spin-payout funding. Without a feature, a round completes after the spin. Omitting round rules permits standalone calculations only.

## Actions and phases

Only `RoundAction.Start` accepts null state. Starting against an existing round is rejected, even after completion.

| Action | Purpose |
| --- | --- |
| `new RoundAction.Start(roundId, stakeUnits)` | Calculate the spin and start an eligible feature |
| `RoundAction.PlayGamble.From(moduleAction)` | Advance the configured module |

Rounds are `GambleActive` or `Completed`. Read `View.Feature.AllowedActions` for module decisions. The higher-card module accepts `HigherCardAction("deal")`, `HigherCardAction("pick", index)`, and `HigherCardAction("collect")`. Index is zero through three. A dealt hand permits only a pick; no collection or redeal can abandon it.

## Calculation example

This console example uses the shipped Gin & Sunrise package. It demonstrates calculation only; production hosts must save private state and draws before publishing each view.

```csharp
using System.Security.Cryptography;
using Talgha.SlotEngine;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;

var game = GamePackageLoader.Load(File.ReadAllText(args[0]));
ISlotEngine engine = new SlotEngine();
var draws = new ExampleRandomSource();
var transition = engine.Apply(game, null,
    new RoundAction.Start("example-round", game.Bets.AllowedTotalStakeUnits[0]), draws);
if (transition.View.Feature?.AllowedActions.Contains("deal") == true)
{
    transition = engine.Apply(game, transition.State,
        RoundAction.PlayGamble.From(new HigherCardAction("deal")), draws);
    transition = engine.Apply(game, transition.State,
        RoundAction.PlayGamble.From(new HigherCardAction("pick", 0)), draws);
}
if (transition.View.Feature?.AllowedActions.Contains("collect") == true)
{
    transition = engine.Apply(game, transition.State,
        RoundAction.PlayGamble.From(new HigherCardAction("collect")), draws);
}
Console.WriteLine($"Final entitlement: {transition.View.FinalPayoutUnits}");

sealed class ExampleRandomSource : IRandomDrawSource
{
    public int Next(DrawRequest request) => RandomNumberGenerator.GetInt32(request.ExclusiveUpperBound);
}
```

## Private state and public view

`RoundTransition.State` contains private state, including hidden module data. `View` contains player-visible information; its feature data can be decoded as `HigherCardView` for the built-in module. The dealer is visible after dealing; choices are revealed only after a pick. The host captures draw evidence separately through its draw source. Never return the whole transition or draw evidence to the player.

`Present(game, state)` validates and projects an existing snapshot without advancing gameplay or drawing randomness. `Revision` counts accepted actions but does not enforce concurrency or request deduplication.

`PendingPayoutUnits` is the current entitlement while gameplay is active. `FinalPayoutUnits` is null until completion, then holds the complete entitlement, including zero for a loss. Spin-payout funding risks the spin win; fixed-award funding preserves the spin payout and adds the module result. Do not add the base spin again to the final amount. A completed round is not proof that a wallet payment occurred.

## Restoration and replay

Use `RoundStateSerializer.Serialize(game, state)` and `Deserialize(game, json)` with trusted private storage. Restoration checks structural consistency, game identity, rules, and exact engine release; it does not authenticate data or independently prove historical mathematics. Earlier releases' snapshots must stay with their original binaries and configuration.

Save each action, resulting state, and the exact draws used by that action. `RoundReplay.Replay(game, steps)` reconstructs gameplay from `RoundReplayStep(action, savedDraws)` records and rejects missing, mismatched, duplicate, or unused draw evidence. Replay opts into recording internally to verify which supplied draws were used. Compare the serialized reconstructed state with the trusted stored snapshot.

The higher-card module draws five cards on each deal; picking and collecting consume no new draws. The host must prevent rerolling committed outcomes after a crash.

## Optional in-memory recording

Tests and diagnostic tools can explicitly wrap a draw source when they need a transcript:

```csharp
var recording = new RecordingDrawSource(draws);
var transition = engine.Apply(game, state, action, recording);
var step = new RoundReplayStep(action, recording.Snapshot());
```

Use a fresh recorder per action when building replay steps: `Snapshot()` contains all unique draws captured by that recorder. This helper records and memoizes in memory only; it does not provide durable allocation. Production hosts with their own draw records can construct replay steps directly from those records without a recorder.

Migration: `RoundTransition` now contains only `State` and `View`. Replace uses of the former `transition.Draws` property with the host's per-action draw records, or explicitly supply a `RecordingDrawSource` and use its `Snapshot()` as above. The `Apply` signature and replay-step format are unchanged. Saved round states remain bound to their original engine release.

## Extension boundary

`ModularGambleRound` delegates feature behavior to `IGambleModule` through the configured `GambleFeature`. Each module owns its rules, actions, state, visibility, and tests. The [module registry](gamble-modules.md#implement-and-register-a-module) supports interchangeable gambles without changing core dispatch or JSON subtype lists.
