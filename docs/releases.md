# Engine releases

The current development code removes the older round composition, validation compatibility callbacks, optional spin build IDs, and ambiguous fingerprint format. Schema 1 and modular rounds are the supported contracts. Gin & Sunrise spin mathematics remains `1.0.0`; its configuration fingerprint changes. Existing snapshots require their original engine and package.

The package version remains `1.0.1` during development. Routine edits do not require a version bump; choose a new version when preparing a release.

## Routine verification

Run `./scripts/verify.ps1` with the pinned .NET SDK, Node.js 24, Python 3.14, and PowerShell 7. It compiles ReleaseMath through the solution, runs the existing tests plus module acceptance tests, independently regenerates the expected return, checks the checked-in package/reference identity, exercises the tiny exhaustive distribution, and proves that rotating a reel without changing RTP cannot reuse the original reference report. It also verifies Unicode canonicalization against Python and restarts a consumer of the packaged DLL to replay a committed spin and hand.

Independent package hashes follow Python's sorted-key compact JSON with ASCII escaping and UTF-8 encoding. ReleaseMath uses the same representation. The independent calculator accepts schema 1 base-spin packages and the shipped higher-card configuration; it does not calculate gamble return or approve arbitrary modules or capped games. Missing/mismatched hashes fail before enumeration.

## Preparing a release bundle

From the repository root:

```powershell
python scripts/prepare-release.py --workers 8
```

The script runs complete routine verification, freezes the resulting package, extracts its exact engine/game bytes, recalculates the independent mean, and builds the enumerator against the frozen DLL. It enumerates all 254,803,968 Gin & Sunrise stop combinations and compares every mathematical field and histogram bin with the reviewed baseline. Package, binary, game, reference, distribution, and replay hashes must agree. Source files must remain unchanged during verification.

Only after every check passes does it rename a staging directory to `artifacts/releases/1.0.1`. An existing version directory is never replaced. Failures leave their staging directory and logs for diagnosis. Use a new package version for changed published artifacts; do not edit, remove, or reuse a sealed release directory to make a check pass. This script is intended for the Windows build environment used by CI.

The bundle contains the NuGet package, frozen engine/game, independent report, current distribution, historical baseline, replay evidence, verification logs, verifier binaries, source archive, source-file hashes, and `manifest.json`. The manifest records package/engine/math identities, source revision, toolchain, checks, and hashes of every companion file. Its approval list starts empty: technical verification does not supply operator, commercial, security, or regulatory sign-off.

The source snapshot excludes generated outputs, local practice data, and temporary files. A clean Git checkout produces a `verified-candidate` with its exact revision. A source-only or dirty checkout produces `local-verification`, with truthful revision/cleanliness fields and a source archive. It cannot masquerade as a clean release candidate. CI uses `--require-git` to reject that condition.

## Release workflow and retention

The `Verify engine release` workflow runs on `v*` tags or manual dispatch. A tag must exactly match the package version, for example `v1.0.1`. The workflow requires clean source and runs the same exhaustive gate before uploading a verified bundle. It does not push a NuGet package or publish a commercial release. Routine `Verify` remains the pull-request gate; expensive enumeration is separate.

Downloaded workflow artifacts expire after the configured retention period (90 days). Before distribution, copy the approved bundle to the organization's permanent release registry with retention/access controls, preserve the Git tag, and prohibit overwriting the package version in the feed. Consume only the package named in the successful manifest. CI artifacts and a local filesystem cannot enforce the policies of an external feed or archival service.

The baseline comparison excludes release fingerprints and hashes while comparing every mathematical field; current artifact bindings are checked separately. Historical `docs/math/gin-and-sunrise-distribution.json` remains bound to its recorded engine DLL hash. New bundles carry their own `distribution.json`; they do not relabel historical evidence. If intentional game mathematics changes, update the game math version and independently review the expected mean and distribution baseline before approving the next release.

## Module acceptance

`ModuleAcceptanceTests` checks deterministic replay, concurrency, immutable inputs, malformed state, bounds, completion, and hidden information against both built-in and external modules. Tests also reject removed schemas and action envelopes.

For a new module, add scenarios through the same public round API with its own legal action sequences, independently calculated outcomes, boundary payouts, and view assertions. Reuse one configured module concurrently with independent draw sources. Snapshot inputs before applying actions and verify they are unchanged; replay the exact action/draw transcript. Assert the specific private fields that must remain hidden, rather than assuming arbitrary JSON views are safe. Archive the module binaries and dependencies with its configuration and mathematical evidence. Passing built-in acceptance tests does not approve untested external code.
