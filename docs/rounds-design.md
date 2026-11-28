# Decision: explicit engine-owned round composition

## Context

The library exposes independent spin and higher-card calculators. Complete gameplay also requires rules connecting them: eligibility, permitted actions, pending winnings, and completion. Those rules need one reusable owner inside the engine. Existing packages, fingerprints, and published spin evidence must remain identifiable.

## Decision

Add `Rounds` to the existing engine library. `RoundEngine` accepts explicit state and actions, delegates mechanics to the calculators, and returns private next state, a public view, and per-action draw evidence. It owns gameplay progression and payout entitlement; it performs no persistence, authentication, wallet, or transport operations.

Use an optional package `round` property selecting `spin-gamble-round-v1`. The legacy policy is a fixed, versioned composition of one spin and its optional higher-card gamble. The builder supports the same opt-in through `RoundRules`. Round configuration participates in the game fingerprint only when present, preserving legacy fingerprints when absent.

## Alternatives and consequences

Changing `SlotEngine.Evaluate` into an interactive operation would obscure its single-spin contract and disrupt callers. Its contract is preserved as a wrapper around SpinCalculator. SlotEngine.Apply is the complete-round entry point and delegates to RoundEngine. ISlotEngine inherits the narrower IRoundEngine contract; legacy custom ISlotEngine implementations retain spin support through explicit default round methods that throw NotSupportedException. They must implement round operations to support the broader API; the concrete SlotEngine supports all operations. Automatically enabling round rules would change existing identities or leave new behavior unidentified; opt-in makes the new composition explicit.

The new `modular-gamble-round-v2` profile addresses the concrete requirement to register different post-spin gambles. Its small module contract owns typed state, actions, validation, and public projection, while explicit trigger and funding policies own entry conditions. Registration occurs at package compilation, and modules are tested through the common round entry point. A general workflow language or arbitrary bonus chaining remains outside this boundary.

Legacy calculator APIs remain available. Normal demo play now uses the complete-round API; its stateless previews remain spin-only. Callers adopting complete rounds use `SlotEngine.Apply` and no longer implement gameplay connections themselves. Persisted state is private, release-bound, and not authenticated merely by passing validation. Payment completion remains distinct from gameplay completion.

## Verification and future review

Verify complete action sequences, illegal actions, payout replacement, hidden-card visibility, snapshot restoration, strict replay, configuration rejection, and unchanged legacy fingerprints. Verify a second, non-card test module from the separate test assembly without changes to core dispatch or global JSON subtype lists. Keep schema 1 identities and the v1 state contract intact; select schema 2 and v2 rules explicitly for modular behavior. See [complete game rounds](rounds.md) for the implemented contracts and usage.

The v2 contract and examples are documented in [gamble modules](gamble-modules.md). Fixed-award funding explicitly adds to retained base winnings; it changes the game mathematics and must have its own configuration identity. Spin-payout funding instead replaces the original entitlement with the module result.
