# Complete game rounds

`SlotEngine.Apply` is the public entry point for gameplay connecting a spin to its configured gamble. Callers submit actions to one entry point; the engine decides eligibility, permitted actions, feature progression, and final payout entitlement. `SlotEngine` delegates round progression to `RoundEngine`, which calls `SpinCalculator` and the selected gamble composition. `SlotEngine.Evaluate` remains a compatibility wrapper for standalone spins.

The engine object retains no player sessions. `Apply` receives immutable private state and returns its successor. Storage, authorization, request deduplication, concurrent-update protection, durable random allocation, and wallet operations remain outside the library. A complete round can span many requests without making the engine object stateful.

## Choose round rules

Two explicit profiles are available. `spin-gamble-round-v1` preserves the original higher-card composition and actions documented below. `modular-gamble-round-v2` supports registered gamble modules, configurable triggers, and explicit funding through schema 2. See [configurable gamble modules](gamble-modules.md) for the v2 package, action, and state contracts.

## Opt in to legacy higher-card rounds

Add this property to a schema 1 game package:

```json
"round": { "rulesVersion": "spin-gamble-round-v1" }
```

This legacy profile has a fixed composition is one spin followed by optional higher-card gambling of the entire capped spin payout. The existing `gamble` property configures the card rules and limits. Without `gamble`, rounds finish immediately after the spin. With it, only positive payouts eligible to double in full enter gambling.

Omitting `round`, or setting it to null, preserves the standalone-calculator configuration and its existing fingerprint. Such definitions cannot be used with `SlotEngine.Apply`. Adding round rules changes the fingerprint and creates a distinct game configuration. The shipped sample packages and their published math evidence retain their original configuration.

In C#, opt in by copying an existing definition:

```csharp
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Rounds;

var standalone = GamePackageLoader.Load(File.ReadAllText(args[0]));
var game = new GameDefinitionBuilder(standalone)
{
    RoundRules = new RoundRules()
}.Build();
```

The [configuration reference](configuration-reference.md) describes both package settings. The [design decision](rounds-design.md) explains why round composition is explicit and versioned.

## Legacy actions and phases

`ISlotEngine.Apply(game, state, action, draws)` is the sole transition entry point. Only `RoundAction.Start` accepts null state. Starting against an existing state is rejected, even when that round is complete: a new round requires null state and a new host-assigned ID.

| Action | Input state | Behavior |
| --- | --- | --- |
| `new RoundAction.Start(roundId, stakeUnits)` | null | Evaluates one spin, then offers eligible gambling or completes the round |
| `new RoundAction.Deal()` | `GambleReady` | Allocates the hidden hand, consumes an attempt, and enters `AwaitingPick` |
| `new RoundAction.Pick(cardIndex)` | `AwaitingPick` | Resolves choice 0–3 using the existing hand; continues or completes according to the gamble rules |
| `new RoundAction.Collect()` | `GambleReady` | Completes gameplay with the current pending winnings |

`GambleReady` permits Deal and Collect. `AwaitingPick` permits only Pick. `Completed` permits no further actions. A committed deal cannot be abandoned by collecting, starting another spin, or dealing again. A new spin does not implicitly collect an earlier round. Explicitly complete the earlier round first.

The engine delegates card mechanics to `HigherCardGamble`: higher doubles, equal preserves, lower loses; exhausting attempts or becoming unable to double again ends positive gambling automatically. See [higher-card rules](higher-card-gamble.md).

## Legacy calculation example

This complete console program demonstrates calculations only. It does not reserve funds, persist state, or settle a wallet. Pass a JSON package path as the first argument. The random source is an illustrative implementation of the library contract, not a claim of production approval.

```csharp
using System.Security.Cryptography;
using Talgha.SlotEngine;
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;

var game = new GameDefinitionBuilder(GamePackageLoader.Load(File.ReadAllText(args[0])))
{
    RoundRules = new RoundRules()
}.Build();
ISlotEngine engine = new SlotEngine();
var draws = new ExampleRandomSource();
var transition = engine.Apply(
    game,
    null,
    new RoundAction.Start("example-round-1", game.Bets.AllowedTotalStakeUnits[0]),
    draws);

if (transition.View.Phase == RoundPhase.GambleReady)
{
    transition = engine.Apply(game, transition.State, new RoundAction.Deal(), draws);
    // In an interactive application, publish View only after saving State and Draws.
    // The player's later choice must use that same saved state.
    transition = engine.Apply(game, transition.State, new RoundAction.Pick(0), draws);
}

if (transition.View.Phase == RoundPhase.GambleReady)
{
    transition = engine.Apply(game, transition.State, new RoundAction.Collect(), draws);
}

Console.WriteLine($"Final entitlement: {transition.View.FinalPayoutUnits}");

sealed class ExampleRandomSource : IRandomDrawSource
{
    public int Next(DrawRequest request) => RandomNumberGenerator.GetInt32(request.ExclusiveUpperBound);
}
```

The caller reacts to engine-provided actions and phases; it does not calculate eligibility, winnings, or whether another attempt is allowed.

## Private state and public view

Each `RoundTransition` contains three different artifacts:

| Property | Audience and purpose |
| --- | --- |
| `State` | Private trusted storage; includes the spin, complete gamble hand, round rules identity, and revision |
| `View` | Player-visible outcome, permitted actions, pending winnings, and final entitlement |
| `Draws` | Private recorded random requests and values for this transition only |

Never return the entire transition or state to a player. Unrevealed choice cards and draw evidence belong in private storage. `GambleView` exposes the dealer after a deal and all choices only after a pick resolves. `SlotEngine.Present(game, state)` validates and projects stored state without consuming draws or advancing gameplay.

`Revision` counts accepted actions; it does not itself enforce concurrency or deduplicate requests. Reapplying a command against an old state is another calculation. The surrounding application must protect its authoritative state.

`PendingPayoutUnits` holds unresolved winnings. `FinalPayoutUnits` is null until gameplay finishes, then contains the gross final entitlement, including zero after a loss. It is not a wallet balance, net profit, or a payment receipt. In the legacy profile, the final gamble amount replaces the original spin entitlement; do not add both. Modular rounds instead use their explicit funding policy, described in [gamble modules](gamble-modules.md#funding-must-be-explicit). The spin cap applies before gambling, and the configured gamble maximum governs later doubles. This profile adds no separate whole-round payout cap.

## State restoration and replay

`RoundStateSerializer.Serialize(game, state)` and `RoundStateSerializer.Deserialize(game, json)` validate private snapshots using the supplied game. Strict restoration binds the snapshot to the game fingerprint, round rules, and engine release identity. Keep the exact game configuration and binary needed to continue an unfinished round; do not silently reinterpret old state under a new release.

Validation establishes structural consistency, not authenticity or proof that the historical spin was correctly calculated. Never accept a private snapshot from the player as authoritative. Preserve state and evidence in trusted storage. To verify historical gameplay, replay the action sequence and its draws.

`RoundReplay.Replay(game, steps)` accepts an `IEnumerable<RoundReplayStep>`, where each step is `new RoundReplayStep(action, transition.Draws)`. Replay starts with the initial action, reproduces each transition, and rejects mismatched, missing, duplicate, or unused draw evidence. It returns the reconstructed final or in-progress `RoundState`; compare that result against the trusted saved snapshot to verify the recorded outcome. For example, compare their canonical `RoundStateSerializer.Serialize(game, state)` values. A snapshot alone cannot replace the preceding action and draw history, and a self-consistent replay transcript is not proof of authenticity.

`Apply` wraps the supplied draw source with in-memory recording and returns only that action's draws. In the legacy profile, a start draws reel stops; each Deal draws five cards; Pick and Collect draw nothing. A modular gamble defines its own draw requirements while using the same recording and replay boundary. Save every transition's action, `State`, and `Draws`, rather than retaining only the final transition. Recording is not durable allocation: the host must make random outcomes recoverable before publishing them and must not reroll committed outcomes after a failure.

## Extension boundary

Round composition and feature mathematics have separate owners. `RoundEngine` selects the explicit legacy or modular composition; it does not implement card dealing or payline mathematics. The modular composition delegates to `IGambleModule` through a compiled `GambleFeature`. New gamble implementations own their rules, actions, state, visibility, validation, and calculation tests, and are supplied through explicit module registration.

The [module registry](gamble-modules.md#implement-and-register-a-module) supports interchangeable post-spin gambles without core dispatcher or serializer edits. It does not provide an arbitrary workflow language, Minesweeper, free spins, or automatic chaining of different bonuses.
