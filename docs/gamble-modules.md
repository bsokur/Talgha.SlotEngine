# Configurable gamble modules

`SlotEngine.Apply` supports one configured post-spin gamble through the `modular-gamble-round-v2` composition. The round processor owns progression and final entitlement; the module owns its mechanics, private state, actions, validation, and visible information. Adding a registered module does not require changing the round dispatcher or its JSON subtype list.

This boundary covers post-spin gambling. It does not add a general workflow language, multiple chained features, or Minesweeper mathematics. Storage, request ownership, durable random allocation, and wallet operations remain outside the engine.

## Package configuration

Schema 2 uses `gambleFeature`; the existing schema 1 `gamble` property retains its original meaning. Do not combine them. Select `modular-gamble-round-v2` for the new feature. The following complete example uses three occurrences of symbol 2 to offer a separately funded 100-unit gamble:

```json
{
  "schemaVersion": 2,
  "profile": "slot-engine-v1",
  "gameId": "scatter-gamble-example",
  "mathVersion": "example-2",
  "visibleRows": 1,
  "symbols": [1, 2],
  "reels": [[1, 2, 1], [1, 2, 1], [1, 2, 1]],
  "paylines": [{ "id": 0, "rows": [0, 0, 0] }],
  "paytable": [{ "symbol": 1, "matchCount": 3, "multiplier": 2 }],
  "allowedStakes": [100],
  "round": { "rulesVersion": "modular-gamble-round-v2" },
  "gambleFeature": {
    "type": "higher-card",
    "rulesVersion": "higher-card-v1",
    "settings": {
      "maximumAttempts": 5,
      "maximumPayoutUnits": 1000
    },
    "trigger": { "type": "scatter-count", "symbol": 2, "minimumCount": 3 },
    "funding": { "type": "fixed-award", "amountUnits": 100 }
  }
}
```

This is an illustrative game definition, not a statement about an approved return or volatility. A fixed award changes the game mathematics and belongs in its versioned math specification.

### Trigger and eligibility are separate

| Trigger | Exact meaning |
| --- | --- |
| `{"type":"any-win"}` | The capped spin payout is positive |
| `{"type":"scatter-count","symbol":2,"minimumCount":3}` | At least three cells on the original board contain symbol 2 |

The count uses the original board before wild expansion. It counts every occurrence, independently of scatter cash awards and their `atMostOnePerReel` setting. The symbol must exist in the game, but does not need to be a paying scatter. Counts must be positive and fit the board geometry.

After a trigger matches, the engine determines the funded amount and asks the selected module whether it can accept that amount. Triggering alone does not guarantee an offer. For example, the higher-card module accepts only a positive amount that can double in full within its maximum.

`IGambleTrigger` provides the C# extension boundary: `ConfigurationKey`, `ValidateRules(game)`, and `Matches(spin)`. Custom triggers can be supplied through `GambleFeature` in a `GameDefinitionBuilder`; the package compiler currently supports the two explicit JSON trigger types above.

### Funding must be explicit

| Funding | Amount at risk | Final round accounting |
| --- | --- | --- |
| `{"type":"spin-payout"}` | Entire capped spin payout | The module result replaces the spin entitlement |
| `{"type":"fixed-award","amountUnits":100}` | Separately awarded 100 units | Original spin payout is retained; the final module amount is added |

No matching trigger or no eligible amount means no feature and no additional award. A fixed award must be positive and eligible for the configured module at game construction. With `spin-payout`, a nonpaying scatter trigger has no amount to gamble and therefore produces no offer. Choose an explicit funded award when that is the intended game rule.

For example, a 200-unit spin plus a fixed 100-unit award retains the 200 while the feature plays. Losing the feature leaves 200; collecting its initial amount gives 300. With `spin-payout`, the 200 itself is at risk and a loss leaves zero. These policies must not be interchanged during a saved round.

`RoundState.PendingPayoutUnits` reports the unresolved whole-round total, including any retained base payout. `View.Feature.AmountUnits` is only the module amount. `FinalPayoutUnits` becomes available when gameplay completes and is not a wallet receipt. The spin cap still applies only to the spin; the module has its own declared payout bound. Construction rejects combinations whose conservative total entitlement can overflow integer accounting.

## Actions and visibility

Start the round through `new RoundAction.Start(roundId, stakeUnits)`, as before. An offered modular gamble has phase `GambleActive`. Its permitted action names and visible information are in `transition.View.Feature`, not the legacy card-specific `Gamble` property.

For higher-card play, send typed actions through the common envelope:

```csharp
var deal = RoundAction.PlayGamble.From(new HigherCardAction("deal"));
var pick = RoundAction.PlayGamble.From(new HigherCardAction("pick", CardIndex: 0));
var collect = RoundAction.PlayGamble.From(new HigherCardAction("collect"));
```

`HigherCardAction` is in `Talgha.SlotEngine.Gambles.Modules`; `RoundAction` is in `Talgha.SlotEngine.Rounds`. Submit one of these to `engine.Apply(game, savedState, action, draws)` only when permitted. The module checks the action and state together: dealing commits the player to a pick, and collection cannot bypass that commitment. A completed round accepts no more actions.

The module's public `HigherCardView` shows the dealer after dealing, and the choices only after picking. Other modules define their own view types. The common `GambleFeatureView` contains the module type, amount, completion flag, allowed action names, and public JSON `Data`.

Private `RoundState.Feature.Data` contains the complete module snapshot. Never expose it or the draw transcript to players. Modules must build a separate public view, not serialize their private state as their view.

## Implement and register a module

Implement `GambleModule<TState,TAction,TView>` using immutable record types:

| Member | Module responsibility |
| --- | --- |
| `Type`, `RulesVersion`, `ConfigurationKey` | Stable identity including every behavior-affecting setting |
| `MaximumPayoutUnits` | Conservative maximum module entitlement |
| `CanOffer(amount)` | Check whether a funded amount can enter the module |
| `ValidateRules(game)` | Validate configuration against the compiled game's public rule data |
| `CreateState(context, draws)` | Create the private initial state |
| `ApplyAction(context, state, action, draws)` | Apply one legal decision |
| `ValidateState(context, state)` | Validate private state and its identity/progress binding |
| `DescribeState(context, state)` | Return `GambleDescription<TView>` with amount, completion, actions, and a safe public view |

The supplied `GambleContext` binds the module to the gamble ID, originating spin ID, initial funded amount, and accepted-action count. `Steps` starts at zero and counts module actions only. The base adapter validates each result using the incremented step count. A module may resolve in one action or use many stages; no shared code assumes Deal/Pick pairs.

The adapter implements the untyped `IGambleModule` boundary through strict `GambleJson` codecs. Settings, state, and action records use camel-case JSON, reject unknown/duplicate fields and missing required fields, and have bounded nesting. The round processor sees an object payload; the implementation performs calculations using its own strongly typed records. Action types are local to the module, so an external implementation does not add entries to `RoundAction`'s subtype list.

Provide an `IGambleModuleFactory` exposing its `Type`, `RulesVersion`, and `Compile(JsonElement settings)` method. Compile settings into an immutable configured module. To register an additional factory alongside the built-in module:

```csharp
var modules = new GambleModuleRegistry([
    new HigherCardModuleFactory(),
    customFactory
]);
var game = GamePackageLoader.Load(packageJson, modules);
```

Here `customFactory` is your `IGambleModuleFactory`. The registry is in `Talgha.SlotEngine.Gambles.Configuration`. `GamePackageLoader.Compile(package, modules)` supports already parsed packages. The default loader uses `GambleModuleRegistry.Default`, containing the higher-card factory. Registrations are captured immutably; duplicate identities, unknown versions, and mismatched factory results are rejected. The registry does not discover or load arbitrary assemblies.

Configured modules and triggers are trusted code: they must stay deterministic and immutable, declare truthful identities and bounds, and support concurrent calls when shared. All outcome randomness must use the supplied draw source. Registration does not sandbox implementation code or prove the correctness of its mathematics.

## Identity, restoration, and replay

The feature's module type, rules version, configuration key, trigger, and funding contribute to the game fingerprint. `RoundState.RulesKey` selects the v2 snapshot semantics; the existing v1 state remains separate. A v2 round stores `Feature` and rejects legacy `Gamble` state, while v1 rejects a modular feature snapshot. Schema 1 packages and their fingerprints remain unchanged.

`RoundStateSerializer` restores the envelope and invokes the configured module to validate its data. The snapshot must match the game fingerprint, round rules, and engine build. Keep the exact release for unfinished historical rounds; there is no silent state migration or reinterpretation under another module.

Use the existing `RoundReplayStep(action, transition.Draws)` records and `RoundReplay.Replay(game, steps)` to reconstruct a round through the same registered module. Module actions serialize inside the common `PlayGamble` envelope. Replay still rejects missing, mismatched, duplicate, or unused draws. Compare the reconstructed snapshot with the trusted saved result; structural validation and replay do not authenticate player-supplied state.

The higher-card adapter retains its existing draw purpose strings and card mathematics. Custom implementations must provide stable draw identities within their round and step, and preserve them for replay under the same rules version.
