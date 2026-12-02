# Gin & Sunrise: launch, spin, gamble, and settlement

This walkthrough explains the proposed [runtime contract](integration-contract.md) and [API examples](api-examples.md) in execution order. These production endpoints and launcher are not implemented by the current library. Domains ending in `.example`, identifiers, and amounts below are illustrative.

This journey uses [Gin & Sunrise 1.0.0](../engine-rules.md) with `higher-card-v1`. Casino promotional spins are a funding option, separate from the game’s cash-paying scatters.

The configured gamble allows five deals and a maximum payout of 1,000,000 accounting units. A positive spin payout is eligible only if it can double in full: `0 < payout <= 500000`. With the example `unitScale = 100`, the gamble ceiling is GEL 10,000, not GEL 1,000,000. Read these values from the pinned package rather than hard-coding them into the frontend.

## Who does what?

| Participant | Responsibility |
| --- | --- |
| Casino website | Shows the game catalog and Play button |
| Casino backend | Authenticates the player and requests an authorized game launch |
| Game frontend | Browser application that renders reels, accepts input, and calls the runtime |
| Talgha runtime | Owns sessions, requests, durable randomness, outcomes, and settlement coordination |
| Talgha.SlotEngine | In-process .NET library called by the runtime to calculate an outcome |
| Casino wallet | Authoritatively reserves/debits money and credits winnings |

The browser does not call the .NET library directly. Opening the game loads frontend assets; each spin invokes the engine on the server through the runtime API.

## Part A: Launch the game

```mermaid
sequenceDiagram
    actor P as Player
    participant C as Casino website
    participant B as Casino backend
    participant R as Talgha runtime
    participant G as Game frontend
    P->>C: Click Play
    C->>B: Request game launch
    B->>R: POST /v1/operator/launches
    R-->>B: 201 launchId, gameUrl, launchToken
    B-->>C: launchUrl
    C->>G: Open game page with launch credential
    G->>R: POST /v1/sessions with launchToken
    R-->>G: 201 sessionId, sessionToken, stateVersion
    G->>R: GET session and pinned game metadata
    R-->>G: Balance, active round, allowed stakes, rules
    G-->>P: Show game ready to play
```

### 1. The player clicks Play on the casino website

The casino website calls its own backend, for example:

```http
POST /api/games/gin-and-sunrise/launch
```

This path is an example casino-owned route, not an Talgha endpoint. The casino backend obtains the player and wallet from its authenticated login session. The browser does not supply trusted wallet identity or casino service credentials.

### 2. The casino backend requests a launch from Talgha

```http
POST /v1/operator/launches
Authorization: Bearer <casino-service-token>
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

The runtime verifies operator authorization, selects an enabled immutable game release, and stores a short-lived launch authorization bound to this player, wallet, release, and accounting context. No spin is evaluated and no stake is charged.

Response, HTTP 201:

```json
{
  "launchId": "launch-123",
  "gameUrl": "https://games.talgha.example/gin-and-sunrise/",
  "launchToken": "<short-lived-opaque-launch-token>"
}
```

`gameUrl` identifies the frontend entry point for the selected release. The opaque `launchToken` authorizes session creation; it is not the later session access token. The runtime enforces expiry and single-session redemption. A matching retry with the original idempotency key returns the original launch receipt.

### 3. The casino opens the game frontend

One concrete browser handoff is for the casino backend to return:

```json
{
  "launchUrl": "https://games.talgha.example/gin-and-sunrise/#launchToken=<encoded-launch-token>"
}
```

The casino website navigates to that URL or loads it in an allowed iframe. The browser downloads the game's HTML, JavaScript, artwork, and sound assets. The game reads the token from the URL fragment and immediately removes the fragment from the visible URL. A fragment avoids sending the token in the frontend HTTP request path or query string. Do not log or send the credential to analytics.

Retain the credential and session-creation idempotency key in tab-scoped recovery state until redemption succeeds; clear the launch credential afterward. This preserves the ability to retry an uncertain redemption. Cross-origin iframe deployments also need an explicit allowed-origin and embedding policy. An implementation can use a validated origin-bound message handoff instead of the fragment, but must define one consistent bootstrap protocol.

### 4. The game frontend exchanges the launch token for a session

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

The frontend uses `Authorization: Bearer <player-session-token>` for subsequent player API requests. The session token is restricted to this player's authorized resources. If creation times out, retry the same launch credential and idempotency key: recover the same session, not another session. If an unredeemed credential definitively expires, obtain a new launch through the casino.

### 5. The frontend loads the current state and game rules

The frontend can make these independent reads together:

```http
GET /v1/sessions/session-123
GET /v1/sessions/session-123/game
GET /v1/sessions/session-123/promotion-grants
```

The session supplies the current version, confirmed balance, and any active round. Game metadata supplies the pinned release identity, allowed stakes, paylines, paytable, symbols, and enabled features. The grant list supplies eligible promotional spins.

Render the game and enable the appropriate controls. If an active round exists, retrieve it before allowing a new spin. If a saved gamble awaits a pick, restore that exact dealer and masked choices. Session creation or page reload must not reset unfinished play.

## Part B: Execute a Gin & Sunrise paid spin

An eligible Gin & Sunrise win enters Collect/Gamble before final payout settlement. A zero win or a positive win above gamble eligibility settles directly. Host or promotion restrictions can also disable the gamble offer.

```mermaid
sequenceDiagram
    actor P as Player
    participant G as Game frontend
    participant R as Talgha runtime
    participant D as Durable runtime storage
    participant W as Casino wallet
    participant E as SlotEngine library
    P->>G: Select stake and press Spin
    G->>R: POST spin with commandId and expected version
    R->>D: Accept once and reserve active round
    R->>W: Reserve stake using stable operation ID
    W-->>R: Funding confirmed
    R->>D: Commit five allocated reel draws
    R->>E: Apply pinned game, null state, Start, committed draws
    E-->>R: RoundTransition with private State, public View, and Draws
    alt Positive win eligible for higher-card gamble
        R->>D: Commit spin outcome and Ready gamble state
        R-->>G: 200 pendingWinnings with Collect and Gamble
        G-->>P: Show spin win as pending
    else No gamble offer
        R->>D: Commit outcome and settlement outbox together
        R->>W: Capture reservation and credit payout once
        W-->>R: Confirmed transaction receipt
        R->>D: Commit settled state and final receipt
        R-->>G: 200 settled round
        G-->>P: Show recorded result and confirmed balance
    end
    Note over G,R: Return 202 if processing or settlement is still underway
```

### 6. The frontend submits the spin

The player selects an allowed stake. At `unitScale = 100`, a stake of 400 units is GEL 4.00. Generate one command UUID for this intended spin and retain the exact request until its outcome is known.

```http
POST /v1/sessions/session-123/spins
Authorization: Bearer <player-session-token>
Content-Type: application/json
```

```json
{
  "commandId": "728e74d5-9357-413d-bd5a-e37f8b903ac2",
  "expectedStateVersion": "0",
  "stakeUnits": "400",
  "funding": { "kind": "wallet" }
}
```

Here version 0 assumes no session transition occurred after creation. Always use the version actually returned by the server. Disable duplicate player submissions while the request is unresolved. A visual spinning animation can begin immediately, but the frontend must not invent the stopping positions or payout.

### 7. The runtime accepts and funds the operation

The runtime checks the command receipt first. A matching retry resumes the same operation. For a new command it verifies the expected version, stake, session ownership, and absence of another active financial round, then stores acceptance atomically.

It assigns `roundId = evaluationId`, persists the funding intent, and reserves the stake through the wallet using a stable key such as `round-123/funding`. If the wallet definitively rejects funding, reject the spin without draws. If the wallet response is uncertain, keep the operation pending and resolve that same funding key.

### 8. The runtime allocates randomness and calls the library

After funding is confirmed, commit five bounded draws for Gin & Sunrise, one per reel. Each draw stores its evaluation ID, ordinal, purpose, bound, and value. Pass the committed transcript through `ReplayDrawSource` to:

```csharp
var transition = engine.Apply(
    pinnedGame,
    null,
    new RoundAction.Start(evaluationId, stakeUnits),
    new ReplayDrawSource(committedDraws));
```

The library returns a `RoundTransition`: private `State` and public `View`. `Apply` uses the runtime's draw source directly without automatically recording draws. The spin result includes stops, boards, expansions, itemized awards, and payout. The engine creates an eligible gamble automatically in `State.Feature`; the runtime saves the complete state and its own draw transcript before publishing the view. The engine does not change the wallet or session. While the round is active, do not enqueue a payout credit. When the round completes, save the state and settlement outbox together, using `View.FinalPayoutUnits` for settlement.

### 9. The runtime offers gamble or settles directly

For this Gin & Sunrise journey, an eligible win remains `pendingWinnings` until the player collects or reaches a terminal gamble outcome. The original stake remains funded; gambling risks the pending win, not another wallet stake. The original spin result never changes. Section 12 below gives the complete command sequence.

For direct settlement, the worker captures the reserved stake and credits `View.FinalPayoutUnits` using `round-123/settlement`. If funding already debited the wallet, do not debit again. A zero payout still finalizes the debit and closes the round.

For example, starting with 10,000 units, a 400-unit stake and an 800-unit payout produce 10,400 units if no other wallet activity occurred. The wallet's confirmed balance is authoritative.

Persist the wallet receipt, settled round, and session transition. Release the active-round slot only when its financial workflow is resolved.

### 10. The frontend displays the outcome and handles pending work

| Response/status | Frontend action |
| --- | --- |
| HTTP 200, `settled` | Animate the saved outcome and display confirmed settlement/balance |
| HTTP 202, `processing` | Keep the operation pending; retrieve the round using `Location` |
| HTTP 202, `settlementPending` | The saved outcome can be shown, but winnings are pending; retrieve status until confirmed |
| HTTP 200, `pendingWinnings` | Show Collect/Gamble controls according to the saved gamble state |
| Definitive rejection | Show the error, refresh session state, and allow a new valid intent |
| Timeout before round ID | Resend the exact original command; do not create another command ID |

Use bounded polling with backoff for `GET /v1/rounds/{roundId}`; it reads status and never requests another evaluation. After a resolved round, refresh `GET /v1/sessions/{sessionId}` for the current version and balance. Historical round responses may contain older snapshots.

The animation uses the server's stops and boards. Its completion is presentation only; the client does not send a separate request to authorize payout.

## Part C: Promotional spins, gamble, and further play

### 11. A promotional free spin uses the same spin route

The casino service creates a grant before play. The frontend reads eligible grants and submits the ordinary spin request with:

```json
{
  "kind": "promotion",
  "grantId": "grant-123"
}
```

This object replaces the request's `funding` field; use a fresh command ID and current session version. The request's stake must match the grant. The runtime reserves one entitlement instead of charging the player, then follows the same draw/evaluate/persist flow. The library still receives the full positive stake. Credit winnings under the pinned promotion policy and consume the entitlement exactly once.

### 12. Play Gin & Sunrise's higher-card gamble

The API uses one command endpoint for three player actions, plus the existing round read endpoint. There are no separate `/deal`, `/pick`, or `/collect` URLs in this proposal.

| Player action | Endpoint | Body-specific field | Allowed saved gamble state |
| --- | --- | --- | --- |
| Gamble / deal again | `POST /v1/rounds/{roundId}/gamble/commands` | `kind: "deal"` | `ready` |
| Pick a hidden card | Same POST endpoint | `kind: "pick"`, `cardIndex: 0..3` | `awaitingPick` |
| Collect winnings | Same POST endpoint | `kind: "collect"` | `ready` |
| Restore after reload | `GET /v1/rounds/{roundId}` | No request body | Any state; no mutation |

All requests require the player's session token. Every new command includes its own UUID and current `expectedStateVersion`. The client never sends the amount to gamble, cards, rules, or outcome; the runtime derives them from saved state. JSON responses below are excerpts and use illustrative cards and amounts, not replay test vectors.

```mermaid
sequenceDiagram
    actor P as Player
    participant G as Gin & Sunrise frontend
    participant R as Runtime and durable storage
    participant E as SlotEngine round API
    participant W as Casino wallet
    R-->>G: pendingWinnings, ready, amount 800
    alt Collect original win
        P->>G: Collect
        G->>R: POST gamble/commands kind=collect
        R->>E: Apply saved state, PlayGamble(Collect), empty draws
        R->>R: Save terminal state and settlement intent
        R->>W: Finalize funded stake and credit 800 once
    else Gamble
        P->>G: Gamble
        G->>R: POST gamble/commands kind=deal
        R->>R: Commit five separate card draws
        R->>E: Apply saved state, PlayGamble(Deal), committed draws
        R->>R: Save hidden hand and command receipt
        R-->>G: awaitingPick, dealer visible, four masked choices
        P->>G: Pick choice 2
        G->>R: POST gamble/commands kind=pick, cardIndex=2
        R->>E: Apply saved state, PlayGamble(Pick(2)), empty draws
        R->>R: Save result and receipt
        alt Won or tied and another deal allowed
            R-->>G: ready, updated amount, reveal all choices
            Note over P,R: Collect or repeat deal then pick
        else Lost or attempt/payout limit reached
            R->>R: Save terminal settlement intent
            R->>W: Finalize once with zero or terminal positive credit
        end
    end
    Note over G,R: Final states become settled after wallet confirmation
```

#### 12a. The spin returns pending winnings

Suppose the spin paid 800 units. The runtime creates the gamble state without drawing any cards and returns HTTP 200:

```json
{
  "roundId": "round-123",
  "stateVersion": "12",
  "status": "pendingWinnings",
  "outcome": { "totalPayoutUnits": "800" },
  "gamble": {
    "status": "ready",
    "amountUnits": "800",
    "attemptsUsed": 0,
    "maximumAttempts": 5,
    "maximumPayoutUnits": "1000000",
    "dealer": null,
    "choices": []
  }
}
```

Show Collect and Gamble. The 800 units are not yet available wallet balance. Version 12 is an example snapshot after processing, not a fixed version every spin will reach.

#### 12b. The player chooses Gamble

```http
POST /v1/rounds/round-123/gamble/commands
Authorization: Bearer <player-session-token>
Content-Type: application/json
```

```json
{
  "commandId": "6fca207e-56bc-4c93-93f5-bc7808dbb3f4",
  "expectedStateVersion": "12",
  "kind": "deal"
}
```

This commits the pending amount before the player sees the dealer. The runtime allocates five separate card draws and calls `engine.Apply` with `RoundAction.PlayGamble.From(new HigherCardAction("deal"))`. Each attempt uses a fresh 52-card deck, dealing one dealer and four choices without replacement. It saves the complete private hand and receipt before returning HTTP 200:

```json
{
  "roundId": "round-123",
  "stateVersion": "13",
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

Show the dealer and four hidden choices. Disable Collect, Spin, Deal again, and Close until a pick resolves. Reloading cannot change the hand. A repeated identical deal command returns the saved operation without another hand or consumed attempt.

Card draws use evaluation identity `gamble/{gambleId}`, ordinals starting at `attemptsUsedBeforeDeal * 5`, and purposes `higher-card-v1/attempt/{attempt}/card/{position}`. Bounds are 52, 51, 50, 49, and 48. Preserve this transcript separately from the original five reel draws. Picks and collection allocate no randomness.

#### 12c. The player picks one of four cards

Send to the same POST endpoint:

```json
{
  "commandId": "8e371c05-a9c4-46ba-99cb-aacb9360d591",
  "expectedStateVersion": "13",
  "kind": "pick",
  "cardIndex": 2
}
```

Index 2 means the third visible choice, not the dealer. The runtime resolves the saved card using `engine.Apply` with `RoundAction.PlayGamble.From(new HigherCardAction("pick", 2))` and an empty draw source, persists the result, and reveals all four choices. Example HTTP 200 response for a win:

```json
{
  "roundId": "round-123",
  "stateVersion": "14",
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

Gin & Sunrise compares ranks only: ace is 14 and suits do not affect the result.

| Pick result | Amount | Next action |
| --- | --- | --- |
| Higher than dealer | Double the pending amount | Collect or deal again if eligible |
| Equal to dealer | Preserve the pending amount | Collect or deal again if eligible; the attempt still counts |
| Lower than dealer | Zero | Save `lost`, enqueue zero-credit settlement, close after confirmation |
| Win/tie after the fifth deal | Resulting positive amount | Automatically collect and settle |
| Win/tie with amount above 500,000 units | Resulting positive amount | Automatically collect; another double would exceed 1,000,000 |

At exactly 500,000 units another deal is allowed if attempts remain. An initial spin win above that threshold is paid directly, not clipped or partially gambled. A terminal pick returns HTTP 202 `settlementPending` while the wallet is unresolved, or HTTP 200 `settled` if confirmed. A nonterminal pick returns HTTP 200 `pendingWinnings`.

#### 12d. Collect the current amount

After the illustrative winning pick, send:

```json
{
  "commandId": "4d487634-f748-466c-8dd7-e98d5013e079",
  "expectedStateVersion": "14",
  "kind": "collect"
}
```

The runtime calls `engine.Apply` with `RoundAction.PlayGamble.From(new HigherCardAction("collect"))` and an empty draw source, saves the terminal state and settlement outbox atomically, and returns HTTP 202 while confirmation is pending:

```json
{
  "roundId": "round-123",
  "stateVersion": "15",
  "status": "settlementPending",
  "gamble": { "status": "collected", "amountUnits": "1600" },
  "settlement": {
    "settlementId": "round-123/settlement",
    "status": "pending",
    "requestedCreditUnits": "1600"
  }
}
```

Collect is also valid immediately in step 12a: use that snapshot's version and a fresh command ID, and settle 800 instead. Do not issue another collect after a terminal pick; automatic collection has already made the settlement decision.

#### 12e. Confirm settlement and enable the next spin

```http
GET /v1/rounds/round-123
Authorization: Bearer <player-session-token>
```

After wallet confirmation, the response has `status: "settled"` and `settlement.creditUnits: "1600"`. The original `outcome.totalPayoutUnits` stays 800. Starting at 10,000 units with a 400-unit spin stake, the final balance is 11,200 units if there was no other activity. Credit 1,600 once, not 800 plus 1,600. Do not charge a second stake for the gamble.

Refresh session state before the next spin. This proposed runtime requires explicit Collect or terminal gamble resolution first; the practice demo's automatic collect-on-spin behavior is a separate host choice.

#### 12f. Handle retries and forbidden transitions

| Situation | Required behavior |
| --- | --- |
| Deal/pick/collect times out | Retry the exact same command ID and payload, or read the round |
| Same command ID, different payload | HTTP 409 `commandPayloadConflict` |
| New command with stale version | HTTP 409 `staleStateVersion`; refresh state |
| Collect, deal, spin, or close while awaiting a pick | HTTP 409 `gamblePickRequired` |
| Pick while Ready, or a new gamble command after terminal state | HTTP 409 `invalidGambleState` |
| `cardIndex` outside 0 through 3 | HTTP 400 `invalidRequest` |
| Reload during a hand | Return the same saved dealer and masked choices until a saved pick |

Lookup of an identical command receipt precedes state-transition validation, so a successful command can still be retried after the round has advanced. Never use retries to redeal or settle again.

### 13. Play again, reconnect, or leave

- **Play again:** refresh state, use its current version, and create a new command ID for a new intended spin.
- **Reconnect:** use the retained session credential, retrieve session state and the active round, and resume its actual phase. If credentials expire, the runtime needs an authenticated recovery policy; opening a replacement session must not cancel or reset the old financial operation.
- **Leave:** call `POST /v1/sessions/{sessionId}/close` with a command ID and current version when idle. An unresolved round or pending winnings blocks explicit closure.
- **Browser disappears:** workers continue an already accepted financial workflow. Socket closure or browser navigation does not cancel a bet. Pending player decisions remain saved; any eventual abandonment policy must be specified separately.

## Implementation boundaries still to decide

Before implementing this proposed flow, agree the frontend hosting URL and allowed embedding origins, session credential lifetime and recovery policy, wallet adapter protocol, and pending-gamble abandonment policy. These details do not change the engine API, but they are necessary to complete the runtime product.
