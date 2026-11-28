# Talgha.SlotEngine

A deterministic .NET 10 reel-strip engine aligned to a first game with five reels, four visible rows, and 40 fixed paylines.

[Gin & Sunrise](samples/GinAndSunriseGame.json) is Talgha's first game. It uses eight ordinary symbols, expanding wilds on the middle three reels, and two independently paying scatters. The game package defines its reel strips, line paths, paytable, and rules.

A spin draws one stop per reel, builds the original board, expands eligible wild reels, evaluates paylines and scatters, and returns one complete immutable result. Scatters count on the original board. The host supplies randomness and owns balances, persistence, and settlement.

The public `SlotEngine.Apply` entry point uses the opt-in [round engine](docs/rounds.md) to own the complete spin-to-gamble lifecycle: eligibility, player actions, feature progression, visibility, and final payout entitlement. It accepts explicit round state and returns the next state without performing external operations. The standalone spin and gamble calculators remain available.

## Try it

Install the SDK in [global.json](global.json), plus Node.js 24 and Python 3.14 for full verification, then run from the repository root:

```powershell
dotnet run --project tools/Talgha.SlotEngine.Simulator -- demo
dotnet run --project tools/Talgha.SlotEngine.Simulator -- tutorial
dotnet run --project tools/Talgha.SlotEngine.Simulator -- simulate 100000 12345
dotnet run --project tools/Talgha.SlotEngine.Simulator -- enumerate samples/PaylineGame.json
./scripts/verify.ps1
```

The [browser runtime](docs/runtime-extraction.md) now lives in the separate `Talgha.SlotRuntime` solution and runs at http://localhost:5188 with practice credits. The simulator prints outcomes and verifies replay. See the [math guide](docs/simulation-and-math.md) for exact returns, test fixtures, and validation limits.

All 40 lines are active. Stakes use integer accounting units and must be one of the package's allowed totals: 40, 80, 200, 400, 800, 2,000, or 4,000. The host defines how units map to currency. For example, add `--stake 400` to simulator commands.

## Guides

- [Start here](docs/start-here.md): run the first game and understand the contract.
- [Game rules](docs/engine-rules.md): the complete Gin & Sunrise specification.
- [Integration](docs/integration.md): runnable host and replay examples.
- [Gamble modules](docs/gamble-modules.md): registered implementations, win/scatter triggers, explicit funding, and strict state/action codecs.
- [Complete rounds](docs/rounds.md): engine-owned gameplay, typed actions, private state, public views, restoration, and replay.
- [Runtime integration contract](docs/runtime/integration-contract.md): proposed production API, durable draws, replay, funding, settlement, and implementation sequence.
- [Runtime API examples](docs/runtime/api-examples.md): proposed requests and responses for sessions, spins, promotions, gamble, wallets, and recovery.
- [Gin & Sunrise player journey](docs/runtime/player-journey.md): launch, spins, higher-card gamble commands, settlement, and recovery with sequence diagrams.
- [Configuration](docs/configuration-reference.md): schema 1/2 packages and validation.
- [Results](docs/results.md): boards, itemized wins, and payout reconciliation.
- [Higher-card gamble](docs/higher-card-gamble.md): optional five-card risk game, rules, replay, and host ownership.
- [Architecture](docs/architecture.md) and [source walkthrough](docs/source-walkthrough.md): code responsibilities.
- [Simulation and math](docs/simulation-and-math.md): experiments and exact fixture enumeration.
- [Code quality](docs/code-quality.md): checks, conventions, and test scope.
- [Engine releases](docs/releases.md): immutable bundles, independent math gates, archived binaries, and module acceptance.

## Engine version 1.0.1

The engine package version is `1.0.1`; Gin & Sunrise game math remains `1.0.0`. This engine release strengthens package-to-math validation and release verification without changing game mathematics. The game package uses ID `gin-and-sunrise`, schema 1, and the `slot-engine-v1` profile. A single call to `Evaluate(game, request, draws)` returns a completed spin. Historical round snapshots still require their original engine binary.

The library supplies a separate higher-card gamble evaluator. The separate runtime includes a local HTTP host, persisted practice sessions, and a five-card gamble UI. Each game package can opt in to the gamble. [MIT license](LICENSE).

Complete-round callers additionally select `round.rulesVersion: "spin-gamble-round-v1"`. This opt-in changes the game fingerprint; existing sample packages retain their published identities. Normal demo play uses SlotEngine.Apply; its non-wagered previews use the standalone spin API. See the [round design decision](docs/rounds-design.md) for compatibility and extension boundaries.

Schema 2 additionally supports `modular-gamble-round-v2` with a registered `gambleFeature`, an explicit trigger, and a funding policy. The built-in higher-card adapter uses the same mathematics; other gamble modules can be supplied without editing the round processor. See [gamble modules](docs/gamble-modules.md).
