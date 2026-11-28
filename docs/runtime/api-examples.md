# Runtime API examples

For the execution order and launch/spin/gamble diagrams, read the [Gin & Sunrise player journey](player-journey.md).

These are proposed Talgha Interactive runtime endpoints, not endpoints implemented by the engine or browser demo. They illustrate the [runtime integration contract](integration-contract.md). Response bodies below are excerpts: omitted game identity, board data, and receipt fields remain required where the contract specifies them. Identifiers, versions, payouts, and balances are illustrative, not verified engine test vectors.

All player routes require a validated player session token. Operator routes require a casino service identity scoped to the operator. Wallet calls use separate service credentials. Internal routes are restricted to operational services. Never accept an operator or player identity solely because it appears in JSON.

Amounts and versions are decimal strings. Examples use GEL with `unitScale: "100"`, so `stakeUnits: "400"` means GEL 4.00. State versions shown in separate examples are independent snapshots; retrieve the actual current version before issuing a new command.

## Endpoint map

| Audience | Method and path | Purpose |
| --- | --- | --- |
| Casino service | `POST /v1/operator/launches` | Authorize a player, wallet, release, and accounting context for launch |
| Player | `POST /v1/sessions` | Redeem a launch authorization and open a session |
| Player | `GET /v1/sessions/{sessionId}` | Recover current session state |
| Player | `GET /v1/sessions/{sessionId}/game` | Read the pinned game's metadata and allowed stakes |
| Player | `POST /v1/sessions/{sessionId}/spins` | Submit a paid or promotional spin |
| Player | `GET /v1/rounds/{roundId}` | Recover a spin and its settlement status |
| Casino service | `POST /v1/operator/promotion-grants` | Grant promotional spins |
| Player | `GET /v1/sessions/{sessionId}/promotion-grants` | Inspect eligible grants and remaining counts |
| Player | `POST /v1/rounds/{roundId}/gamble/commands` | Deal, pick, or collect pending winnings |
| Player | `POST /v1/sessions/{sessionId}/close` | Close an idle session |
| Runtime to wallet | `POST /wallet/v1/reservations` | Reserve player funds |
| Runtime to wallet | `POST /wallet/v1/settlements` | Finalize debit and credit |
| Runtime to wallet | `GET /wallet/v1/operations/{operationId}` | Resolve uncertain funding or settlement |
| Internal | `POST /internal/v1/rounds/{roundId}/replay-verifications` | Verify archived execution without financial effects |
| Internal | `POST /internal/v1/rounds/{roundId}/reconciliations` | Resolve incomplete financial processing |

Wallet paths illustrate an adapter contract. A casino's existing protocol may have different routes while preserving the same guarantees. These interfaces need not all be separate HTTP services.

## 1. Authorize launch and create a session

Casino service request:

```http
POST /v1/operator/launches
Idempotency-Key: launch-123
Content-Type: application/json
```

```json
{
  "playerId": "player-42",
  "walletId": "wallet-42",
  "gameId": "gin-and-sunrise",
  "currency": "GEL",
  "unitScale": "100"
}
```

Response, HTTP 201:

```json
{
  "launchId": "launch-123",
  "gameUrl": "https://games.talgha.example/gin-and-sunrise/",
  "launchToken": "<short-lived-opaque-launch-token>"
}
```

The server selects an enabled immutable release and binds it to this launch. The authenticated casino must be authorized for the named player and wallet. Keep launch tokens out of logs.

Player request:

```http
POST /v1/sessions
Idempotency-Key: session-create-123
Content-Type: application/json
```

```json
{
  "launchToken": "<short-lived-opaque-launch-token>"
}
```

Response, HTTP 201:

```json
{
  "sessionId": "session-123",
  "sessionToken": "<player-session-token>",
  "stateVersion": "0",
  "status": "open",
  "gameId": "gin-and-sunrise",
  "currency": "GEL",
  "unitScale": "100"
}
```

Consume a launch once. A matching authorized retry recovers the same session through the original receipt rather than creating another session. Changed payloads under either idempotency key return 409. The client retains its launch credential until session creation is resolved.

## 2. Read session state and game metadata

```http
GET /v1/sessions/session-123
Authorization: Bearer <player-session-token>
```

Response, HTTP 200:

```json
{
  "sessionId": "session-123",
  "stateVersion": "12",
  "status": "open",
  "activeRoundId": null,
  "balance": { "units": "10000", "version": "wallet-77" }
}
```

```http
GET /v1/sessions/session-123/game
Authorization: Bearer <player-session-token>
```

Response, HTTP 200:

```json
{
  "gameId": "gin-and-sunrise",
  "mathVersion": "1.0.0",
  "reelCount": 5,
  "visibleRows": 4,
  "paylineCount": 40,
  "allowedStakeUnits": ["40", "80", "200", "400", "800", "2000", "4000"],
  "gamble": { "enabled": true, "maximumAttempts": 5 }
}
```

The complete metadata also carries the pinned release identity, presentation symbols, paylines, paytable, and scatter rules. Gamble availability requires both package support and host eligibility; metadata alone does not authorize gambling a particular win.

## 3. Submit a paid spin

```http
POST /v1/sessions/session-123/spins
Authorization: Bearer <player-session-token>
Content-Type: application/json
```

```json
{
  "commandId": "728e74d5-9357-413d-bd5a-e37f8b903ac2",
  "expectedStateVersion": "12",
  "stakeUnits": "400",
  "funding": { "kind": "wallet" }
}
```

Response while work continues, HTTP 202 with `Location: /v1/rounds/round-123`:

```json
{
  "commandId": "728e74d5-9357-413d-bd5a-e37f8b903ac2",
  "roundId": "round-123",
  "evaluationId": "round-123",
  "stateVersion": "13",
  "status": "processing",
  "outcome": null,
  "settlement": null
}
```

If the complete round settles before the request returns, return HTTP 200 with the settled representation instead. An offered gamble uses `pendingWinnings` with HTTP 200: calculation is complete and player input is required, but winnings have not been credited.

## 4. Retrieve the settled round or retry after a timeout

```http
GET /v1/rounds/round-123
Authorization: Bearer <player-session-token>
```

Response, HTTP 200, for a spin settled without gamble:

```json
{
  "roundId": "round-123",
  "evaluationId": "round-123",
  "status": "settled",
  "stakeUnits": "400",
  "currency": "GEL",
  "unitScale": "100",
  "funding": { "kind": "wallet", "playerDebitUnits": "400" },
  "outcome": {
    "rawPayoutUnits": "800",
    "capAdjustmentUnits": "0",
    "totalPayoutUnits": "800"
  },
  "settlement": {
    "settlementId": "round-123/settlement",
    "status": "confirmed",
    "creditUnits": "800",
    "walletTransactionId": "wallet-tx-901"
  },
  "balance": { "units": "10400", "version": "wallet-79" }
}
```

The full outcome includes the boards and itemized awards. The balance example assumes the previous balance was 10,000 units and no other activity occurred: `10000 - 400 + 800 = 10400`.

If the initial POST timed out before returning a round ID, resend its exact body with the same command ID and expected version. The server looks up the receipt before validating the current version. It returns the existing operation without another debit, allocation, or credit. Do not generate a new command ID to recover an uncertain spin.

## 5. Grant and use promotional free spins

Only a casino service may create grants:

```http
POST /v1/operator/promotion-grants
Idempotency-Key: campaign-77-player-42
Content-Type: application/json
```

```json
{
  "playerId": "player-42",
  "gameId": "gin-and-sunrise",
  "currency": "GEL",
  "unitScale": "100",
  "stakeUnits": "400",
  "spinCount": 10,
  "expiresAt": "2026-12-01T00:00:00Z",
  "winningsPolicyId": "cash-credit-v1"
}
```

Response, HTTP 201:

```json
{
  "grantId": "grant-123",
  "availableSpins": 10,
  "reservedSpins": 0,
  "consumedSpins": 0
}
```

The runtime validates the operator's approved policy and game eligibility. Identical idempotency-key retries return the same grant; changed payloads return 409. The example cash policy credits the entire payable engine win as cash; other policies need explicit accounting rules.

Player discovery:

```http
GET /v1/sessions/session-123/promotion-grants
Authorization: Bearer <player-session-token>
```

Response, HTTP 200:

```json
{
  "grants": [
    {
      "grantId": "grant-123",
      "stakeUnits": "400",
      "availableSpins": 10,
      "reservedSpins": 0,
      "consumedSpins": 0,
      "expiresAt": "2026-12-01T00:00:00Z"
    }
  ]
}
```

Use the normal spin endpoint with this body and the session's current version:

```json
{
  "commandId": "219f53ea-7035-4947-9264-11e4a6fbe95d",
  "expectedStateVersion": "20",
  "stakeUnits": "400",
  "funding": { "kind": "promotion", "grantId": "grant-123" }
}
```

The engine still evaluates stake 400. The player debit is zero. Reservation changes available/reserved counts to 9/1; successful finalization changes reserved/consumed counts to 0/1. Retries cannot consume another entitlement. The spin response follows the same round contract as a paid spin.

## 6. Deal, pick, and collect a gamble

These commands are allowed only on a round with eligible pending winnings. Each distinct command requires a new UUID; retries retain that UUID and its exact payload.

```http
POST /v1/rounds/round-456/gamble/commands
Authorization: Bearer <player-session-token>
Content-Type: application/json
```

Deal request:

```json
{
  "commandId": "6fca207e-56bc-4c93-93f5-bc7808dbb3f4",
  "expectedStateVersion": "30",
  "kind": "deal"
}
```

Response, HTTP 200, after saving the committed hand:

```json
{
  "roundId": "round-456",
  "stateVersion": "31",
  "status": "pendingWinnings",
  "gamble": {
    "status": "awaitingPick",
    "amountUnits": "800",
    "attemptsUsed": 1,
    "dealer": { "rank": 8, "suit": "hearts" },
    "choices": [null, null, null, null]
  }
}
```

Picking uses the same endpoint:

```json
{
  "commandId": "8e371c05-a9c4-46ba-99cb-aacb9360d591",
  "expectedStateVersion": "31",
  "kind": "pick",
  "cardIndex": 2
}
```

Response, HTTP 200, for an illustrative win:

```json
{
  "roundId": "round-456",
  "stateVersion": "32",
  "status": "pendingWinnings",
  "gamble": {
    "status": "ready",
    "amountUnits": "1600",
    "attemptsUsed": 1,
    "lastOutcome": "won",
    "selectedCardIndex": 2,
    "dealer": { "rank": 8, "suit": "hearts" },
    "choices": [
      { "rank": 3, "suit": "clubs" },
      { "rank": 8, "suit": "spades" },
      { "rank": 12, "suit": "diamonds" },
      { "rank": 6, "suit": "hearts" }
    ]
  }
}
```

Collect request:

```json
{
  "commandId": "4d487634-f748-466c-8dd7-e98d5013e079",
  "expectedStateVersion": "32",
  "kind": "collect"
}
```

Response while wallet confirmation is pending, HTTP 202:

```json
{
  "roundId": "round-456",
  "stateVersion": "33",
  "status": "settlementPending",
  "settlement": {
    "settlementId": "round-456/settlement",
    "status": "pending",
    "requestedCreditUnits": "1600"
  }
}
```

After confirmation, `creditUnits` is 1,600. The original spin's `totalPayoutUnits` remains 800. Do not credit both amounts. Collect before the first deal is also valid. Collect, another deal, spin, and session closure while awaiting a pick return 409 with `gamblePickRequired`. A terminal pick automatically enters settlement; a loss settles zero. Invalid card indices return 400.

## 7. Error and conflict responses

Stale version, HTTP 409:

```json
{
  "error": {
    "code": "staleStateVersion",
    "message": "Refresh the session before submitting a new command.",
    "currentStateVersion": "21"
  }
}
```

Changed payload under an existing command ID, HTTP 409:

```json
{
  "error": {
    "code": "commandPayloadConflict",
    "message": "This command ID belongs to a different request."
  }
}
```

Insufficient funds confirmed by the wallet, HTTP 422:

```json
{
  "error": {
    "code": "insufficientFunds",
    "message": "The wallet could not fund this stake."
  }
}
```

Other business errors include `unsupportedStake`, `promotionUnavailable`, and `promotionStakeMismatch`. A wallet timeout is not `insufficientFunds`: retain the operation and return processing status while resolving the original transaction. For a definitively rejected new intent, refresh state before creating a replacement command; never change an uncertain command's payload.

## 8. Close a session

```http
POST /v1/sessions/session-123/close
Authorization: Bearer <player-session-token>
Content-Type: application/json
```

```json
{
  "commandId": "cbbdd96d-4798-48f1-93c3-7f728ac74185",
  "expectedStateVersion": "40"
}
```

Response, HTTP 200:

```json
{
  "sessionId": "session-123",
  "stateVersion": "41",
  "status": "closed"
}
```

Only close an idle session. Return 409 for an unresolved round or pending winnings. Closure does not reset balance, discard evidence, refund a spin, or erase receipts. Matching retries return the saved closure result; authorized history remains readable.

## 9. Runtime-to-wallet funding and settlement

These calls are made by the runtime, never by the player browser. This example assumes a wallet that supports reservation and atomic capture-plus-credit.

```http
POST /wallet/v1/reservations
Content-Type: application/json
```

```json
{
  "operationId": "round-123/funding",
  "walletId": "wallet-42",
  "roundId": "round-123",
  "currency": "GEL",
  "unitScale": "100",
  "amountUnits": "400"
}
```

Response, HTTP 200:

```json
{
  "operationId": "round-123/funding",
  "status": "reserved",
  "reservationId": "reservation-123"
}
```

After storing the outcome and settlement outbox entry:

```http
POST /wallet/v1/settlements
Content-Type: application/json
```

```json
{
  "operationId": "round-123/settlement",
  "walletId": "wallet-42",
  "roundId": "round-123",
  "reservationId": "reservation-123",
  "currency": "GEL",
  "unitScale": "100",
  "captureUnits": "400",
  "creditUnits": "800"
}
```

Response, HTTP 200:

```json
{
  "operationId": "round-123/settlement",
  "status": "confirmed",
  "walletTransactionId": "wallet-tx-901"
}
```

Resolve a lost acknowledgment using the same operation ID, URL-encoded in the path:

```http
GET /wallet/v1/operations/round-123%2Fsettlement
```

The response returns the original operation status and receipt. Same-ID/same-payload POST retries return the same receipt; changed payloads return 409. An absent lookup result does not authorize a new operation ID: retry the original idempotent operation. Promotional settlement uses a validated promotion reservation and zero player debit. Wallets that debit during funding must not debit again during settlement.

## 10. Internal replay and reconciliation

```http
POST /internal/v1/rounds/round-123/replay-verifications
Idempotency-Key: replay-check-123
```

Response after a completed verification, HTTP 200:

```json
{
  "roundId": "round-123",
  "status": "matched",
  "drawCount": 5,
  "completeResultMatched": true
}
```

Replay loads the archived request, exact release, and transcript. It never generates fresh draws or contacts the wallet. A mismatch returns a verification failure record and triggers review; it cannot overwrite the original outcome.

```http
POST /internal/v1/rounds/round-123/reconciliations
Idempotency-Key: reconciliation-123
```

Response, HTTP 202:

```json
{
  "roundId": "round-123",
  "status": "queued",
  "settlementId": "round-123/settlement"
}
```

The worker queries or retries existing financial operations with their original IDs. It does not create a new spin, change payout, or issue an automatic refund. These actions are authorized, audited, and deduplicated. Read the updated round through the authorized operational service; players retain access only to their public round representation.
