# Round composition design

The engine owns gameplay transitions; the host owns authorization, durable state, randomness allocation, retries, and settlement.

Schema 1 selects `modular-gamble-round-v2`. A configured `GambleFeature` combines module, trigger, and funding. `RoundEngine` coordinates the spin and feature; each module owns its actions, private state, public view, and rules. Adding a module requires registration, not a new round dispatcher branch.

`ISlotEngine` requires round operations and standalone `Evaluate`. There are no default methods for spin-only implementations. `Evaluate` remains a supported pure calculation API used by the simulator and math verifier; `Apply` advances full rounds.

The current development code removes the old `gamble` property, card-specific round actions and views, component `Validate(GameDefinition)` callbacks, and optional build identity. It does not migrate previous saved states. Keep their original binaries and configuration for historical replay.

All components validate through `IGameComponent.ValidateRules(GameValidationContext)`. Payout bounds are compiled before gameplay is enabled. Child policy keys always use length prefixes to avoid ambiguity.

Verification covers complete module action sequences, invalid actions, funding, hidden cards, strict restoration, release binding, and replay. Removed contracts have rejection tests. See [complete rounds](rounds.md) and [gamble modules](gamble-modules.md).
