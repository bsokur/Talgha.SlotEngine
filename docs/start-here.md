# Start here

The default game is [Gin & Sunrise](../samples/GinAndSunriseGame.json): five ordered reel strips, four visible rows, and 40 fixed paylines. Read the [rules](engine-rules.md) before changing its mathematics.

## Run

Use .NET SDK 10.0.401 from [global.json](../global.json):

```powershell
dotnet run --project tools/Talgha.SlotEngine.Simulator -- demo
dotnet run --project tools/Talgha.SlotEngine.Simulator -- tutorial
dotnet run --project tools/Talgha.SlotEngine.Simulator -- simulate 100000 12345 --stake 400
```

`demo` uses curated Gin & Sunrise stops to demonstrate expanding wilds and a scatter payout, prints both boards, then verifies replay. With an explicit package path it uses stop zero on every reel. Its payout ratio is not an RTP estimate. `tutorial` runs the packaged [C# example](../samples/TutorialExample.cs), including result serialization and draw replay. `simulate` samples independent uniform stops with a seeded offline generator.

## Integrate

Load a schema 1 package once. Give every spin a stable host identifier and an allowed total stake. Supply an `IRandomDrawSource` and call `ISlotEngine.Evaluate`. The result contains the standalone spin payout. For complete gameplay with an optional gamble, use `ISlotEngine.Apply` and the [round API](rounds.md); settle only after the round completes.

Store the package, its fingerprint, engine and rules versions, request, draw transcript, and completed result when reproducibility matters. Authenticate stored data and enforce idempotent settlement in the host. [Integration examples](integration.md) are compiled against the produced NuGet package by verification.

## Verify

```powershell
./scripts/verify.ps1
```

See [code quality](code-quality.md) for the checks and prerequisites. Large simulations are separate [math experiments](simulation-and-math.md).
