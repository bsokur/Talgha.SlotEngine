# Talgha Interactive runtime integration contract

Status: proposed runtime contract, version 1. This document specifies work for the host service; it does not describe an existing production HTTP API.

See [runtime API examples](api-examples.md) for concrete session, spin, promotion, gamble, wallet, and recovery requests and responses.

Follow the [player journey](player-journey.md) for step-by-step launch, play, settlement, and recovery sequences with diagrams.

For complete gameplay, the runtime wraps `ISlotEngine.Apply(game, state, action, draws)` with player authorization, durable execution, random allocation, and settlement. `Evaluate` remains available for standalone calculations. The proposed spin/wallet contract below uses the [round API](../rounds.md), which owns gameplay transitions and private/public state. Runtime HTTP responses are projections of the public view, not serialized private engine state. Casino promotional free spins use the same calculation with host-managed funding.

This proposal originally targeted the single-spin library and Gin & Sunrise. It builds on [host integration](../integration.md), [architecture](../architecture.md), [completed results](../results.md), and the separate [higher-card gamble](../higher-card-gamble.md).

## 1. Ownership and scope

| Capability | Library support | Runtime responsibility |
| --- | --- | --- |
| Game configuration | Immutable definitions, validation, canonical fingerprint | Release registry, session binding, archived packages and binaries |
| Spin calculation | Stake validation, boards, awards, caps, immutable completed result | Authorization, transport API, orchestration |
| Randomness | `IRandomDrawSource`, typed requests, recording and replay helpers | Production source and durable allocation |
| Replay | Re-evaluation from recorded draws and strict result serialization | Evidence storage, integrity protection, replay worker |
| Player and round state | Explicit gameplay state and revision; no player accounts | Sessions, ownership, durable state versions, active rounds, promotional entitlements |
| Financial effects | Returns the payable amount | Funding, wallet transactions, settlement, reconciliation |
| Retry handling | In-memory draw memoization | Durable receipts, database constraints, cross-process coordination |
| Higher-card gamble | Evaluator, round eligibility, transitions, immutable private state, and public projection | Command authorization, private-state persistence, funding, settlement |

The current round API supports persisted round transitions, validation, public projection, and replay. The standalone spin calculator has no spin continuation or in-game free-spin mode. Recovery requires the original engine/package and committed draw evidence.

The [extracted practice runtime](../runtime-extraction.md) demonstrates persisted sessions and retries. Its single-process file store is not a distributed wallet backend. The older `/api/round` endpoint uses an expiring in-memory retry cache and is not the production contract below.

## 2. Identity and accounting

- Authentication supplies the trusted operator and player identity. Every command and read verifies ownership of the session or round.
- A session pins an immutable game release, wallet, currency, and `unitScale`. `unitScale` is the positive integer number of accounting units per major currency unit. These bindings cannot change during a round.
- The client assigns `commandId` once per intended action and preserves it across retries.
- The runtime assigns a globally unique `evaluationId` when accepting a new spin. For this contract, `roundId` equals `evaluationId`.
- Deduplication is scoped by `(operatorId, playerId, commandId)`. The canonical command payload includes the session ID and every accepted request field.
- Amounts and versions are decimal strings in public JSON. Parse amounts into checked `long` values; never use floating-point arithmetic. Engine DTOs retain their existing types and serialization.
- `stakeUnits` is the full mathematical stake, including when a promotion pays for the spin. The package's allowed stakes remain authoritative.

An accepted operation stays bound to its original release. A deployment must retain or route to the original binaries for unfinished operations and historical replay.

## 3. Spin request

Proposed endpoint:

```http
POST /v1/sessions/{sessionId}/spins
```

Wallet-funded request:

```json
{
  "commandId": "728e74d5-9357-413d-bd5a-e37f8b903ac2",
  "expectedStateVersion": "12",
  "stakeUnits": "400",
  "funding": {
    "kind": "wallet"
  }
}
```

Promotional request:

```json
{
  "commandId": "219f53ea-7035-4947-9264-11e4a6fbe95d",
  "expectedStateVersion": "12",
  "stakeUnits": "400",
  "funding": {
    "kind": "promotion",
    "grantId": "grant-123"
  }
}
```

The runtime validates ownership, request shape, stake eligibility, and funding eligibility before evaluation. Reject unknown fields. A promotional stake must equal the grant's configured stake. A client cannot select another player's grant, change the grant's game, or supply its own promotional terms.

Production requests do not accept seeds, reel stops, draws, outcome data, or a showcase option. Game and accounting identity come from the pinned session rather than client overrides.

Both funding modes start a round through the same engine invocation:

```csharp
var action = new RoundAction.Start(evaluationId, stakeUnits);
var transition = engine.Apply(game, null, action, draws);
```

## 4. Spin response and retrieval

```http
GET /v1/rounds/{roundId}
```

POST and GET use the following public round representation:

| Field | Contract |
| --- | --- |
| `commandId`, `roundId`, `evaluationId` | Stable identifiers across retries |
| `stateVersion` | Session version associated with the returned snapshot |
| `status` | `processing`, `settlementPending`, `settled`, `rejected`, `cancelled`, or `reviewRequired`; optional gamble adds `pendingWinnings` |
| `game` | Game ID, math version, fingerprint, engine version, engine build ID, rules version |
| `stakeUnits`, `currency`, `unitScale` | Pinned accounting context |
| `funding` | Funding kind, grant reference when applicable, confirmed player debit when known |
| `outcome` | Null until durably recorded; immutable after that |
| `settlement` | Stable settlement ID, status, confirmed credit and wallet transaction references when known |
| `balance` | Optional confirmed wallet snapshot with its own version; never an estimated balance |
| `error` | Stable error code and safe explanation when applicable |

`outcome` contains `initialStops`, `originalGrid`, `evaluatedGrid`, `expandedReels`, `lineAwards`, `scatterAwards`, `rawPayoutUnits`, `capAdjustmentUnits`, and `totalPayoutUnits`. Board coordinates are zero-based; preserve cell identity across expansion. Preserve the full original `SpinEvaluation` separately with `SpinResultSerializer`.

A newly completed spin returns HTTP 200. Accepted work still processing or awaiting settlement returns HTTP 202 with a `Location` pointing to the round. GET returns the current authorized resource. A retry returns that same operation's status; it does not create another spin. After finalization, the stored final response is stable and may contain a historical balance snapshot.

| Condition | POST response |
| --- | --- |
| Invalid shape, unknown field, malformed identifier | 400 with `invalidRequest` |
| Missing authentication / unauthorized session | 401 / 403 |
| Missing authorized resource | 404 |
| Stale session version | 409 with `staleStateVersion` |
| Command ID reused with a different payload | 409 with `commandPayloadConflict` |
| Another financial round is active | 409 with `roundInProgress` |
| Unsupported stake, insufficient funds, unavailable promotion | 422 with a specific business error code |
| Accepted operation has an uncertain external outcome | 202; retain the same operation for recovery |

Do not report an uncertain funding or settlement response as a definitive rejection. An unexpected transport failure is also not evidence that the operation did not commit; clients retry the same command or retrieve the round.

## 5. Durable random allocation

For the current Gin & Sunrise generator, allocate exactly five draws:

| Ordinal | Purpose | Exclusive upper bound |
| --- | --- | --- |
| 0 through 4 | `initial/reel/{ordinal}` | Length of the corresponding reel strip |

Each value must be uniformly allocated in `[0, ExclusiveUpperBound)`. Wild expansion and award evaluation consume no further randomness. This draw plan is specific to this pinned generator and release; it is not a universal rule for custom game policies.

1. Persist acceptance and the pinned release.
2. Confirm funding or reserve a promotional entitlement.
3. Allocate and durably commit the complete five-entry `RecordedDraw` batch.
4. Construct `ReplayDrawSource` from the committed transcript.
5. Evaluate and persist the result.

Enforce uniqueness on `(evaluationId, ordinal)`. Repeated allocation returns the same value. A changed purpose or bound under the same key is an integrity error. No draw reaches the evaluator before the batch is committed. Concurrent allocation attempts must converge on the stored batch.

A remote allocation provider must accept a stable allocation ID and support lookup or equivalent idempotent retry. An uncertain response must not cause a replacement allocation. A local allocator may commit the complete batch atomically; uncommitted candidate values are never exposed or used to evaluate an outcome.

`Apply` uses the runtime's draw source directly and returns only private state and a public view; it does not record or memoize draws. The runtime owns the authoritative per-action draw transcript. `RecordingDrawSource` is an explicit opt-in for in-memory recording and memoization in tests and diagnostic tools, not durable production allocation. `RoundReplay` uses it internally to check exact draw usage. `ReplayDrawSource` never replaces missing or mismatched entries with new random values. Production allocation must preserve that behavior.

## 6. Persisted evidence and replay

| Record | Required data |
| --- | --- |
| Command | Validated payload, canonical payload hash, identifiers, trusted operator/player binding, expected version |
| Accounting | Currency, unit scale, stake, funding kind, wallet/grant reference, promotion terms and version |
| Release | Exact package bytes or immutable archive reference, fingerprint, schema/profile, math version, engine version, rules version, engine build ID |
| Executable artifacts | Original engine binary and required custom policy assemblies |
| Random allocation | Every complete `DrawRequest` and value, allocation ID, provider identity/version |
| Outcome | Exact serialized `SpinEvaluation`, integrity metadata, evaluation timestamp |
| Workflow | Phase, version, worker fencing token, funding intent and receipt, settlement intent, outbox entries |
| Completion | Wallet transaction references, settlement receipt, final response |
| Audit | State transitions, retries, errors, cancellation and reconciliation decisions |

Protect these records against unauthorized reads and alteration. A fingerprint or result hash identifies content but does not authenticate it. Successful result deserialization validates structure and accounting, not engine provenance or permission to settle.

Replay procedure:

1. Load the archived release and verify its identity, including the engine build.
2. Reconstruct the exact original `SpinRequest`.
3. Evaluate exclusively through the stored transcript and `ReplayDrawSource`.
4. Compare the complete serialized result with the archived result.
5. Verify all expected transcript entries were consumed, with no unexplained extras.

The runtime supplies the consumption check; `ReplayDrawSource` checks requested entries but does not itself require every supplied entry to be used. Replay never allocates randomness, updates player state, or contacts the wallet. Missing evidence or a mismatch enters review rather than silently replacing the original record.

## 7. Idempotency, concurrency, and recovery

For every authorized request, look up its receipt before comparing the current session version:

- Identical command ID and payload: return or resume the existing operation.
- Same command ID with different payload: reject with 409 and apply no effects.
- New command: atomically compare `expectedStateVersion`, reserve the active round, insert acceptance, and increment the session version.

Every committed session transition increments its version. Duplicate requests do not. Keep one active financial round per session initially; a settled or definitively rejected/cancelled round releases that slot. A round requiring review retains it until explicitly resolved. An optional pending gamble also keeps the slot occupied.

Wallet-level atomic funding checks protect multiple sessions spending from one wallet. Promotional entitlement reservation must also be atomic across sessions. Session version checks alone do not protect either shared resource.

Workers use database-enforced ownership and fencing or equivalent conditional writes. An expired worker cannot overwrite a newer worker's progress. All external calls retain stable operation IDs even when worker ownership changes. In-process locks are insufficient across service instances.

Keep duplicate-command and financial transaction evidence for the financial record's lifetime. Archiving must preserve deduplication; an expired cache must not make an old command executable again.

Normal progression:

```text
Accepted -> FundingPending -> Funded -> DrawsCommitted
         -> Evaluated/SettlementPending -> Settled
```

The outcome, settlement intent, and outbox entry commit together at `Evaluated/SettlementPending`. These are runtime recovery stages, not engine checkpoints.

| Failure point | Recovery |
| --- | --- |
| Funding call times out | Query/retry the original funding ID; allocate no draws until confirmed |
| Draw allocation response is lost | Retrieve the same allocation; do not request a replacement |
| Process stops after draws commit | Evaluate the original request from those draws |
| Evaluation finishes but result save fails | Re-evaluate from the committed draws with the original release |
| Result/outbox commit succeeds but response is lost | Return the stored operation; continue settlement |
| Wallet commits but acknowledgment is lost | Query/retry the original settlement ID |
| Missing release, corrupt evidence, mismatched replay | Hold for review; preserve funding and evidence |

Rejected commands with durable acceptance retain their terminal receipt. Cancellation requires a recorded decision and confirmed release or reversal of funding. Never discard a known outcome or automatically refund it because settlement timed out.

## 8. Settlement handoff

Persist this intent with the outcome and transactional outbox entry:

```text
settlementId
operatorId, playerId, walletId
roundId, evaluationId
currency, unitScale
fundingReservationId or promotionReservationId
playerDebitUnits
creditUnits
resultReference and integrity metadata
```

Use stable operation keys such as `{evaluationId}/funding`, `{evaluationId}/settlement`, and `{evaluationId}/reversal`. Reuse with a changed financial payload must fail.

For a normal spin, `creditUnits = TotalPayoutUnits`. It is a gross payable win. Do not subtract the stake again or credit itemized awards in addition to the total:

```text
sum(LineAwards.BasePayoutUnits) + sum(ScatterAwards.BasePayoutUnits)
    == RawPayoutUnits

RawPayoutUnits - CapAdjustmentUnits == TotalPayoutUnits
```

The funding adapter must distinguish reserved funds from an already confirmed debit. Finalization captures a reservation once; it must not debit again when funding already performed the debit.

Prefer atomic wallet finalization of debit and credit. If the casino wallet exposes separate operations, persist their progress and use stable idempotency keys for each step. The outbox provides retryable delivery; the receiving wallet must provide deduplication and authoritative lookup or equivalent retry guarantees.

Mark settlement complete only after confirmation. Close zero-payout rounds explicitly. A database transaction in the runtime does not make a remote wallet call atomic with local persistence.

## 9. Casino promotional free spins

A promotional grant specifies the eligible player, game/release eligibility, fixed stake, available count, expiry, currency, and winnings policy/version. The runtime reserves one entitlement before draw allocation and records its association with the round.

- The engine receives the ordinary positive stake and calculates normally.
- The player's debit is zero; funding and entitlement consumption remain auditable.
- Retries cannot consume a second entitlement.
- Grant expiry or a configuration update after acceptance does not change the accepted round's pinned terms.
- Store the engine payout independently from any promotion-specific credit allocation or restrictions, including the reason and policy version for a difference.
- Release an entitlement only through an authorized cancellation; do not release it because a known result or wallet response is inconvenient or delayed.

No core engine change is needed when promotional spins use the existing game rules. Special reels, multipliers, or scatter-triggered bonus mechanics require an explicit game/rules change and release identity.

## 10. Optional higher-card gamble

When enabled by the pinned configuration and host policy, eligible winnings enter `pendingWinnings` before wallet credit. The runtime uses the independent evaluator and retains the original spin result unchanged.

Persist gamble state, command receipt, and its separate draw transcript before revealing the dealer. Keep hidden cards and private command history out of public responses. Picking and collecting must follow the saved state; a restart cannot produce a replacement hand or bypass a required pick.

Settle exactly one terminal amount: the collected original win or the final gamble amount, never both. A terminal loss still closes the round. Apply the same version checks, command deduplication, release binding, and settlement guarantees to gamble commands. Define promotion eligibility for gambling explicitly in the pinned promotion policy.

## 11. Minimum host interfaces

These are proposed runtime ports, not interfaces already supplied by the engine. Operation names describe required semantics; concrete DTOs and storage technology belong to the runtime implementation.

| Interface | Minimum operations and guarantee |
| --- | --- |
| `IGameReleaseRegistry` | Resolve the session's pinned release; retrieve archived package and executable identity |
| `IRuntimeStore` | Accept/deduplicate commands; compare-and-swap state; atomically persist transitions, outcomes, receipts, and outbox; claim/recover work with fencing |
| `IDurableDrawAllocator` | `AllocateOrGetAsync(evaluationId, drawPlan)` and transcript retrieval; one immutable committed allocation |
| `IFundingGateway` | Reserve/query wallet funding or promotional entitlement; release/reverse only an authorized cancellation |
| `ISettlementGateway` | Apply/query settlement by stable ID; reject changed payloads; return authoritative transaction receipts |
| `IReplayArchive` | Store/read immutable release and execution evidence with integrity verification |

Authentication supplies trusted request context. A spin coordinator, recovery worker, settlement dispatcher, and replay verifier compose these ports. Ports may share one database or implementation; they do not require separate services. If evidence is stored outside the runtime database, commit its durable immutable reference before marking the dependent operation ready.

The engine-facing randomness port remains `IRandomDrawSource`. Preallocated Gin & Sunrise draws can use the existing `ReplayDrawSource` unchanged.

## 12. Prioritized implementation sequence

| Priority | Deliverable | Completion evidence |
| --- | --- | --- |
| 1 | Freeze DTOs, unit conversion, session binding, errors, and release registry | Accepted rounds resolve the exact package and executable build after deployment |
| 2 | Durable acceptance, receipts, versions, active-round ownership | Concurrent duplicate commands produce one round; changed payloads and stale versions have no effects |
| 3 | Funding and durable random allocation | Crashes and retries preserve the reservation, evaluation ID, and full draw transcript |
| 4 | Engine orchestration and replay archive | Archived inputs reproduce the complete result; missing, changed, or extra evidence fails verification |
| 5 | Settlement outbox and reconciliation | Lost responses and repeated delivery never duplicate debit or credit; zero wins close correctly |
| 6 | Promotional free spins | Entitlements cannot be overspent; fixed stakes and pinned winnings rules survive retries and expiry |
| 7 | Optional higher-card gamble | Hidden hands survive restart; required picks cannot be bypassed; only the terminal amount settles |
| 8 | Operational rollout gate | Failure-injection tests cover every durable boundary, multiple workers, cross-session spending, wallet outages, and release upgrades |

Priorities 1 through 5 are the core production integration. Promotional spins require priority 6; gamble requires priority 7. Apply the rollout gate to every enabled feature before production use.
