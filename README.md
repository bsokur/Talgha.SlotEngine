# Talgha.SlotEngine

A deterministic .NET 10 reel-strip engine aligned to a first game with five reels, four visible rows, and 40 fixed paylines.

[Gin & Sunrise](samples/GinAndSunriseGame.json) is Talgha's first game. It uses eight ordinary symbols, expanding wilds on the middle three reels, and two independently paying scatters. The game package defines its reel strips, line paths, paytable, and rules.

A spin draws one stop per reel, builds the original board, expands eligible wild reels, evaluates paylines and scatters, and returns one complete immutable result. Scatters count on the original board. The host supplies randomness and owns balances, persistence, and settlement.

The public `SlotEngine.Apply` entry point uses the opt-in [round engine](docs/rounds.md) to own the complete spin-to-gamble lifecycle: eligibility, player actions, feature progression, visibility, and final payout entitlement. It accepts explicit round state and returns the next state without performing external operations. The standalone spin and gamble calculators remain available.

## Try it

Install the SDK in [global.json](global.json), plus Python 3.14 and Bash for full verification, then run from the repository root:

```bash
python -m pip install -r scripts/requirements-dev.txt
dotnet run --project tools/Talgha.SlotEngine.Simulator -- demo
dotnet run --project tools/Talgha.SlotEngine.Simulator -- tutorial
dotnet run --project tools/Talgha.SlotEngine.Simulator -- simulate 100000 12345
dotnet run --project tools/Talgha.SlotEngine.Simulator -- enumerate samples/PaylineGame.json
bash scripts/verify.sh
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
- [Configuration](docs/configuration-reference.md): schema 1 packages and validation.
- [Results](docs/results.md): boards, itemized wins, and payout reconciliation.
- [Higher-card gamble](docs/higher-card-gamble.md): optional five-card risk game, rules, replay, and host ownership.
- [Architecture](docs/architecture.md) and [source walkthrough](docs/source-walkthrough.md): code responsibilities.
- [Simulation and math](docs/simulation-and-math.md): experiments and exact fixture enumeration.
- [Code quality](docs/code-quality.md): checks, conventions, and test scope.
- [Engine releases](docs/releases.md): immutable bundles, independent math gates, archived binaries, and module acceptance.

## Engine development status

The engine package version is `1.0.1`; Gin & Sunrise spin mathematics remains `1.0.0`. Packages use schema 1 and the `slot-engine-v1` spin profile. The current development code removes the older round API and validation callbacks. Earlier snapshots require their original engine binary.

The library supplies a higher-card gamble module through the round API. The separate runtime includes a local HTTP host, persisted practice sessions, and a five-card gamble UI. Each game package can opt in to the gamble. [MIT license](LICENSE).

Complete-round callers select `round.rulesVersion: "modular-gamble-round-v2"`. Gin & Sunrise includes these rules and its higher-card `gambleFeature`. Use `SlotEngine.Apply` for round progression and `SlotEngine.Evaluate` for standalone spin calculations. See the [round design decision](docs/rounds-design.md).

A `gambleFeature` selects a registered module, trigger, and funding policy. Other gamble modules can be supplied without editing the round processor. See [gamble modules](docs/gamble-modules.md).