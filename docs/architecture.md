# Architecture

SlotEngine is the public facade for complete rounds and standalone spins. It delegates to RoundEngine for round progression and SpinCalculator for spin mathematics. Game definitions are immutable, randomness is supplied by the host, and outcomes contain enough detail for presentation and replay. Neither API retains player sessions or performs external operations.

## Execution

1. Validate the request and stake against the game.
2. Draw one bounded stop per reel and build the original board.
3. Expand visible wilds on eligible reels.
4. Evaluate fixed paylines on the expanded board.
5. Evaluate each scatter type on the original board.
6. Validate itemized awards, sum them, apply an explicit spin cap, and return the result.

`SlotEngine.Evaluate` retains no state between calculations. Its spin has no continuation, free-spin mode, or feature multiplier.

The optional [higher-card gamble](higher-card-gamble.md) remains a separate stateless calculator. It accepts and returns private gamble state after a completed spin; it is never invoked by `SlotEngine.Evaluate`. Its deck, limits, and transition rules have their own identity. Standalone callers coordinate these operations themselves.

For definitions selecting `spin-gamble-round-v1`, [RoundEngine](rounds.md) owns that coordination inside the engine: it evaluates a spin, offers an eligible gamble, routes subsequent actions, and determines round completion and final entitlement. `RoundState` is explicit input/output, not mutable state retained by the processor. Private snapshots and per-action draw evidence remain separate from the public `RoundView`. See the [design decision](rounds-design.md) for the versioned composition boundary.

For `modular-gamble-round-v2`, `ModularGambleRound` evaluates the configured trigger and funding policy, then delegates creation, actions, validation, and public projection to the registered `IGambleModule`. The compiled game definition retains that configured module; no mutable global registry or runtime assembly discovery is involved. See [gamble modules](gamble-modules.md).

## Responsibilities

| Component | Responsibility |
| --- | --- |
| `Configuration` | Strict schema 1/2 loading, policy construction, validation, canonical game fingerprint |
| `Definitions` | Immutable symbols, strips, paylines, paytable, and accepted stakes |
| `Grid` | Board representation and strip-stop generation |
| `Wilds` | Ordinary substitution and deterministic reel expansion |
| `Wins` | Left-to-right line matching and highest-award selection |
| `Scatters` | Independently counted and paid scatter symbols |
| `Limits` | Optional whole-spin payout cap |
| `SlotEngine` | Public gameplay facade: Apply, Present, ValidateState, and standalone Evaluate |
| `SpinCalculator` | Single-spin sequencing across the feature policies |
| `Randomness` | Typed draw requests, fixed stops, recording, and replay |
| `Spins` | Requests, complete results, and strict result serialization |
| `Gambles` | Independent higher-card calculator, typed module adapters, immutable registration, triggers, and funding policies |
| `Rounds` | Complete gameplay progression, typed actions, state validation, visibility, final entitlement, snapshot serialization, and replay |
| Simulator | Offline experiments, statistics, demo, and replay verification |

Features own their models, behavior, and validation. See the [source walkthrough](source-walkthrough.md) for engine, demo, and test locations.

The core retains configurable geometry for small verification games. The package's `gin-and-sunrise` layout enforces five reels, four rows, and 40 distinct valid paths.

## Extension boundary

Use `GameDefinitionBuilder` to define a game in C#. This three-reel game has one payline and a classic wild that substitutes for a cherry.

```csharp
using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Wilds;
using Talgha.SlotEngine.Wins;

var cherry = new SymbolId(1);
var wild = new SymbolId(2);
var blank = new SymbolId(3);
var strip = new ReelStrip([cherry, wild, blank]);
var game = new GameDefinitionBuilder
{
    GameId = "classic-wild-example",
    MathVersion = "1",
    VisibleRows = 1,
    Symbols = [cherry, wild, blank],
    Reels = [strip, strip, strip],
    Paylines = [new Payline(0, [0, 0, 0])],
    Paytable = [new PaytableEntry(cherry, matchCount: 3, multiplier: 5)],
    Bets = new BetDefinition([1]),
    Policies = new GamePolicies
    {
        Wins = new PaylineWinEvaluator(
            new OrdinaryWildSubstitution(wilds: [wild], targets: [cherry]),
            new HighestPayingAward())
    }
}.Build();
```

The game pays five units for `cherry, wild, cherry` at a one-unit stake. Substitution is part of the payline evaluator. The wild occupies one cell throughout the spin.

`GameDefinitionBuilder` captures collections, validates base rules and builds indexes, resolves policies, calculates the fingerprint, then validates components and compiles payout bounds for each allowed stake. Execution is blocked until construction succeeds, even if a callback retains a failed definition.

New components should implement `IGameRulesValidator.ValidateRules`. Top-level and nested checks use the original `IGameComponent.Validate` contract: explicit legacy implementations take precedence; otherwise the default interface forwards to `ValidateRules`. Callbacks can read the fingerprint. Nested substitution and selection policies are validated once, in that order.

Custom evaluators declare paying symbols through `GetPayingSymbols`. Expansion requires each wild source in both `IsWildSource` and `SubstitutionSymbols`; decorators must forward these declarations. Put all behavior settings in `ConfigurationKey` and declare conservative payout bounds.

Runtime checks use captured symbol declarations and bounds. Components remain trusted code: their configuration and behavior must stay stable and deterministic, and support concurrent calls when shared. The engine does not clone components or enforce their immutability. New mechanics require an explicit rules/version decision.

Round, spin, gamble, and draw identities, including draw purposes, must be nonblank and contain well-formed Unicode. Invalid UTF-16 surrogate sequences are rejected before random draws are allocated; valid text is preserved without trimming or normalization.

The engine does not own accounts, wallets, concurrency control, durable storage, transport APIs, or UI assets. The host supplies production randomness and handles atomic, idempotent settlement.

## Version identity

The first release is package version 1.0.0, using schema 1 and the `slot-engine-v1` rules profile. Retain the exact package, math version, engine version, and game fingerprint with replay records. Future mathematical or execution changes need an explicit version decision.

Optional round rules select `spin-gamble-round-v1` or `modular-gamble-round-v2` and contribute to the fingerprint when configured. Omitting them retains the legacy fingerprint. A restored round must match its configured rules, game fingerprint, and engine release; structural validation does not establish authenticity. Full action/draw replay verifies the recorded gameplay calculations.

Payline evaluators combine the substitution and award-selection keys in a fixed order. When either key contains the separator `][`, the evaluator encodes each key's length to identify the pair unambiguously.
