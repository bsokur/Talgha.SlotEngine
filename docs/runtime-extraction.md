# Runtime extraction

The browser demo and its tests have moved into the independent `Talgha.SlotRuntime` solution. They are no longer projects in `Talgha.SlotEngine.sln`. The engine repository contains the library, simulator, benchmarks, math tooling, and engine tests.

In a sibling checkout layout, run the runtime with:

```powershell
dotnet run --project ../Talgha.SlotRuntime/src/Talgha.SlotRuntime.Api --launch-profile http
```

The runtime has Domain, Application, Infrastructure, and API projects. It consumes an exact engine NuGet package rather than a project reference or linked engine sources. It has its own SDK/build configuration, package lock files, CI, .NET/browser tests, and published-host restart smoke test.

The existing browser experience remains available in Development/Practice mode. Production startup is deliberately unsupported until durable command processing, random allocation, authentication, wallet settlement, and recovery have been implemented. The runtime README and `docs/production-roadmap.md` distinguish the current implementation from that remaining work.

Existing private session files must remain with their original engine build and resolved game fingerprint. Do not rewrite identifiers or silently migrate pending hands. The extracted runtime's migration guide explains how to reuse a compatible local data directory.

The runtime bootstrap dependency is the frozen, locally verified engine `1.0.1` package. Production distribution still requires a traceable release through the engine release process. This extraction does not publish packages or create a GitHub remote.

The current development engine retains package version 1.0.1 but has changed API contracts. The extracted runtime must migrate its package configuration, actions, state, and custom component validation before updating its dependency; its frozen 1.0.1 setup is historical.
