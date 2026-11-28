# Code organization and verification

Organize code and tests by feature, with one top-level type per file. Keep private helpers with their owner. See [architecture](architecture.md) for boundaries and the [source walkthrough](source-walkthrough.md) for locations.

## Checks

Use the SDK pinned in [global.json](../global.json), Node.js 24 for the dependency-free browser tests, and Python 3.14 for independent mathematics and release-evidence tests. From the repository root:

```powershell
./scripts/lint.ps1
./scripts/verify.ps1
```

Lint restores and builds the solution, including ReleaseMath, in Release with analyzers, verifies formatting without edits, and checks unused imports and braces. `-NoRestore` skips restore after dependencies are present. Full verification then runs engine .NET tests, independent Python math/self-checks, cross-language canonical hash checks, a same-RTP/mismatched-package rejection, release-evidence regression tests, CLI checks, documentation links, package inspection, two isolated NuGet consumer programs, and packaged restart/replay. Runtime and browser verification now belong to the separate runtime solution. Full first-game enumeration belongs to the separate [engine release gate](releases.md).

[Directory.Build.props](../Directory.Build.props) and [.editorconfig](../.editorconfig) define the enforced rules. Lint also checks `IDE0005` and `IDE0011` explicitly.

## Readability conventions

Rider 2025.3 cannot resolve `Microsoft.Bcl.AsyncInterfaces` for SDK code-style analysis at design time. Those analyzers run in real builds; editor inspections, .NET analyzers, and StyleCop remain enabled. Reload the solution after changing this setting.

- Keep short calls compact; multiline arguments start below the opening parenthesis, one per line (`SA1116`/`SA1117`).
- Use named arguments where similar values could be confused, and braces for control-flow bodies.
- Separate validation, calculation, and result construction. Extract helpers for meaningful operations.
- Comments should explain constraints, non-obvious reasoning, or public contracts. Keep shared rules in their owning guide and link to them elsewhere.

StyleCop is development-only; only its argument-layout rules are enabled. `SA0001` is disabled because tools and tests do not enable XML documentation analysis.

Run `dotnet format Talgha.SlotEngine.sln --no-restore` to apply available fixes. Mixed argument lists reported by `SA1117` require manual reflow; the formatter has no fix for that rule. Re-run lint after those edits.

## Behavioral coverage

Tests cover independently calculated line payouts; wild substitution and expansion; both scatter types and their interaction with expansion; exact stake scaling; payout reconciliation and overflow bounds; deterministic recording and replay; result serialization; invalid package rejection; and simulator accounting, cancellation, and enumeration limits.

Exact fixture distributions and release evidence live in [simulation and math](simulation-and-math.md). Passing tests verify implementation behavior; they do not certify return or volatility.
