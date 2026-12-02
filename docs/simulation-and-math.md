# Simulation and mathematics

Gin & Sunrise has a theoretical base-spin RTP of **96.000602353%** under independent uniform reel stops and the configured uncapped payout rules. The independent calculation uses the strips and paytable in the 1.0.0 game package.

## Commands

Run from the repository root:

```bash
dotnet run --project tools/Talgha.SlotEngine.Simulator -- demo
dotnet run --project tools/Talgha.SlotEngine.Simulator -- simulate 100000 12345
dotnet run --project tools/Talgha.SlotEngine.Simulator -- simulate 1000000 8675309 samples/GinAndSunriseGame.json --stake 400
dotnet run --project tools/Talgha.SlotEngine.Simulator -- enumerate samples/PaylineGame.json
```

`demo` uses fixed stops and verifies recording/replay. The default demonstrates three expanding reels and a scatter payout. An explicit package path selects stop zero on each reel. Demo payout ratios are not RTP estimates.

`simulate [count] [seed] [package.json]` samples independent uniform initial stops. It defaults to 100,000 spins, seed 12345, and Gin & Sunrise. Seed reproducibility is tied to the .NET runtime, exact package, and engine rules; retain those identities with results.

`enumerate [package.json] [--max-combinations N]` checks every initial-stop tuple. It defaults to the same Gin & Sunrise package and rejects enumeration above 1,000,000 tuples unless the limit is explicitly increased. Use the tiny fixture for a quick exact check. Gin & Sunrise's five 48-stop strips have 254,803,968 stop tuples.

Every command accepts `--stake N`; the package must allow that total. Counts, limits, and stake options must be positive integers. Ctrl+C cancels a run without reporting completed-run statistics.

## Round allocation benchmark

The benchmark tool can measure Gin & Sunrise round actions independently of runtime storage and network operations:

```bash
DOTNET_TieredCompilation=0 DOTNET_gcServer=0 dotnet run -c Release --project tools/Talgha.SlotEngine.Benchmarks -- --round-recording round-recording.json
```

Run this command in Bash, or set those process environment variables before launching from another shell. The JSON records runtime settings, seven samples of 2,048 operations per workload, allocated bytes, collection counts, and outcome hashes. Setup and two warmup batches are excluded from measurements. Workloads cover 256 seeded spin boards, individual deal/pick/collect actions on a fixed winning state, and a complete winning round with one gamble attempt. One complete-round operation contains four `Apply` calls.

For a before/after comparison, build this same harness against each engine version, alternate isolated process runs, and compare outcome hashes before interpreting measurements. The hashes cover private states and public views, excluding engine build/version identity. Report allocation volume separately from retained RAM, and do not infer production throughput from these single-threaded, fixed-source measurements. Running without arguments retains the existing standalone-spin benchmark.

## Exact Gin & Sunrise expectation

The independent standard-library Python audit is [analyze-gin-and-sunrise.py](../scripts/analyze-gin-and-sunrise.py). It derives per-reel evaluated-symbol probabilities for each line, evaluates symbol sequences independently of the engine, and adds original-board scatter expectations. Line expectations add by linearity even when paylines overlap. The method requires independent reel stops and no payout cap; it does not assume independent paylines.

```bash
python scripts/analyze-gin-and-sunrise.py
```

The checked-in [exact audit](math/gin-and-sunrise-exact.json) records the package identity and rational results:

| Contribution | RTP |
| --- | --- |
| Line awards | 93.573261818% |
| Scatter 10 | 1.213670267% |
| Scatter 11 | 1.213670267% |
| Total | 96.000602353% |

The exact base-spin return is 2,446,133,441 / 2,548,039,680. Expansion occurs on at least one middle reel with probability 1 − (11/12)³ = 22.974537037%. All allowed stakes produce the same theoretical RTP because every base-spin award scales exactly with stake.

## Exact base-spin distribution

The release enumerator evaluates every one of the **254,803,968** equally likely reel-stop combinations at stake 40 using the engine's public spin API. It counts how often each gross payout occurs and checks the exact return fraction against the independent Python calculation above. The historical engine-1.0.0 [complete payout distribution](math/gin-and-sunrise-distribution.json) records the histogram, the engine and game hashes, and a stop combination attaining the maximum.

| Measure | Result |
| --- | ---: |
| Spins with a positive payout | 113,766,240 (44.648535458%) |
| Population payout standard deviation | 3.562734034× stake |
| Largest attainable base-spin payout | 343.8× stake |
| Stops attaining the maximum | 64 combinations |
| Maximum base-spin payout at stake 40 | 13,752 units |
| Maximum base-spin payout at stake 4,000 | 1,375,200 units |

One maximum-win board uses stops `[17, 19, 39, 19, 33]`. The enumerator plays that board at all seven allowed stakes to check the scaling. The [post-spin gamble](higher-card-gamble.md) has a separate ceiling of 1,000,000 units. The operator's accounting-unit value determines the financial exposure in currency.

The checked-in histogram is historical evidence for the exact DLL hash recorded below. A package named `1.0.0` alone does not establish that identity: verify the extracted DLL hash before using it to reproduce the historical report. Preserve the original report and binary together. For the current engine, [prepare a new release bundle](releases.md); its freshly generated distribution is compared with this mathematical baseline and bound to the new binary. The source distribution includes the enumerator under `tools/Talgha.SlotEngine.ReleaseMath`, release replay scripts under `scripts`, and the independent reference under `docs/math`.

```bash
frozen="$PWD/artifacts/releases/gin-and-sunrise-1.0.0"
frozen_engine="$frozen/Talgha.SlotEngine.dll"
dotnet build tools/Talgha.SlotEngine.ReleaseMath/Talgha.SlotEngine.ReleaseMath.csproj -c Release "-p:EngineAssembly=$frozen_engine"
dotnet tools/Talgha.SlotEngine.ReleaseMath/bin/Release/net10.0/Talgha.SlotEngine.ReleaseMath.dll "$frozen/GinAndSunriseGame.json" docs/math/gin-and-sunrise-exact.json "$frozen/reproduced-distribution.json"
```

Check `EngineSha256` in the reproduced report against `C4625A780103F901625D45C1E37391083B6C81491F7FB3ED4648B20B4E19B93C`, then compare the payout counts and return fraction to the checked-in distribution. An optional final integer argument selects the number of workers.

## Gin & Sunrise 1.0.0 simulation

On 11 November 2026 the Release simulator sampled three independent seeded runs of 1,000,000 base spins at a total stake of 40 units. All three ran on .NET 10.0.12 using engine `1.0.0`, build `c227a934-e0eb-4e00-b586-8e4de1cb3363`, rules `slot-engine-v1`, and game fingerprint `9B8796CEA614E09C93D88CA8E6FA1727023CFFE0A37A62E712BB4872B5B8070D`. The prespecified diagnostic was a pooled mean within four estimated standard errors of the independent exact mean.

| Seed | Staked units | Paid units | Observed RTP |
| --- | ---: | ---: | ---: |
| 73001 | 40,000,000 | 38,267,792 | 95.669480% |
| 73002 | 40,000,000 | 38,371,223 | 95.928058% |
| 73003 | 40,000,000 | 38,499,868 | 96.249670% |
| Combined | 120,000,000 | 115,138,883 | 95.949069% |

The pooled return was **0.249 estimated standard errors** below the independent exact mean. Its approximate 95% interval was **95.5434%–96.3547%**. The payout standard deviation was approximately **3.584818 times stake**, based on the per-run sample standard deviations rounded to six decimals. **44.627600%** of spins returned a positive payout, including wins below stake. **22.960567%** of spins expanded at least one reel.

Reproduce a row with `simulate 1000000 73001 samples/GinAndSunriseGame.json --stake 40`, substituting the seed from that row. The independent Python audit includes hand-calculated checks via `python scripts/analyze-gin-and-sunrise.py --self-check`. Its canonical JSON hash identifies the package data; the engine fingerprint also covers the resolved rules.

## Reading the reports

Reports include RTP, hit frequency, raw line contribution, each scatter type's raw contribution, expansion frequency, expanded reel count, cap adjustments, largest observed payout, and payout bands. Simulations also show payout standard deviation and an approximate 95% confidence interval for RTP.

Line and scatter contributions are before any cap. Their sum minus cap adjustment reconciles to the payable RTP. Gin & Sunrise has no cap.

A confidence interval estimates sampling error for independent spins; rare large awards may need much larger runs to stabilize. A matching RTP alone does not establish the intended volatility or distribution. Use fresh validation seeds after tuning and record the run count, stake, runtime, package fingerprint, and engine versions.

## Exact verification fixture

[PaylineGame.json](../samples/PaylineGame.json) has three four-stop reels and one paying line. Its 64 equally likely outcomes include 54 zero payouts, two payouts of 400 units, and eight payouts of 600 at a 100-unit stake:

- Total stake: 6,400 units.
- Total payout: 5,600 units.
- Exact RTP: 87.5%.
- Hit frequency: 15.625%.

These facts independently verify enumeration and accounting. They do not describe Gin & Sunrise. [Reference vectors](reference-vectors.json) provide selected fixed-stop checks for this tiny package.

## Release criteria

For each math release, retain the independent expectation calculation, fresh simulation results, the chosen volatility specification, and approval of maximum financial exposure in the intended currency. Changes to mathematical inputs require a new math version and fresh analysis. The [release gate](releases.md) binds the independent report's canonical package hash before enumeration, compares every distribution field with the reviewed baseline, and records the exact engine/package hashes. Hash validation proves identity, not approval or authenticity of the reference.
