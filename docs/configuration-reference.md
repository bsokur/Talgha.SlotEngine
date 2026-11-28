# Configuration reference

`GamePackageLoader.Load(json)` reads a strict schema 1 or schema 2 game package. Unknown or duplicate properties, missing required data, and invalid rule combinations are rejected. Package loading compiles and validates immutable game data before play.

The first-game package is [GinAndSunriseGame.json](../samples/GinAndSunriseGame.json). The following complete small fixture illustrates the required data without hiding its exact mathematics:

```json
{
  "schemaVersion": 1,
  "profile": "slot-engine-v1",
  "gameId": "tiny-verification-game",
  "mathVersion": "1.0.0",
  "visibleRows": 2,
  "symbols": [1, 2, 3],
  "reels": [[1, 1, 2, 3], [1, 1, 2, 3], [1, 1, 2, 3]],
  "paylines": [{ "id": 0, "rows": [1, 1, 1] }],
  "paytable": [
    { "symbol": 1, "matchCount": 3, "multiplier": 6 },
    { "symbol": 2, "matchCount": 3, "multiplier": 4 },
    { "symbol": 3, "matchCount": 3, "multiplier": 4 }
  ],
  "allowedStakes": [100]
}
```

## Required fields

| Field | Meaning |
| --- | --- |
| `schemaVersion` | 1 for legacy packages; 2 enables modular gamble configuration |
| `profile` | Exactly `slot-engine-v1` |
| `gameId` | Stable game identity |
| `mathVersion` | Host-defined mathematical version |
| `visibleRows` | Positive visible board height |
| `symbols` | Distinct integer symbol IDs |
| `reels` | Left-to-right strips with symbols in exact stop order |
| `paylines` | Distinct IDs and paths, each selecting one valid row per reel |
| `paytable` | Unique symbol/match-count entries with positive line-stake multipliers |
| `allowedStakes` | Distinct positive integer total stakes, exactly divisible by the line count |

## Optional fields

| Field | Meaning |
| --- | --- |
| `layout` | `gin-and-sunrise` enforces five reels, four rows, and 40 fixed paths; omit for general geometry |
| `wilds` | Object with `symbols` and `substitutesFor` arrays |
| `symbolPriority` | Preferred symbol order for equal payout and equal match-count ties |
| `expandingWilds` | Object with a single `symbol` and zero-based eligible `reels` |
| `scatters` | Array of independent rules with `symbol`, `thresholds`, and `atMostOnePerReel` |
| `gamble` | Optional legacy post-spin rules. Omission disables gambling. Gin & Sunrise selects `higher-card-v1` (commit before reveal), 5 attempts and a 1,000,000-credit ceiling. |
| `round` | Optional object selecting `spin-gamble-round-v1`, or `modular-gamble-round-v2` with schema 2; omission retains standalone calculator configuration |
| `gambleFeature` | Schema 2 registered module, settings, explicit trigger, and explicit funding; cannot coexist with legacy `gamble` |
| `winLimitMultiplier` | Positive whole-spin payout ceiling as a multiple of total stake; omitted means no cap |

Each scatter threshold has `minimumCount` and `totalStakeMultiplier`. The highest qualifying threshold pays; different scatter rules add independently. Scatters always evaluate the original board.

An expanding symbol must be a configured wild. Eligible reel indices are distinct and valid. The package cannot declare the same symbol as both scatter and wild. Each scatter type is distinct. With `atMostOnePerReel: true`, only the first visible occurrence of that scatter on each reel contributes to the award, scanning from the top row.

The compiler rejects undeclared symbol references, duplicate line paths, invalid row indices, incompatible wild targets, duplicate thresholds, fractional line stakes, and potential overflow at the largest allowed stake. Payout bounds include every independent scatter payout in addition to line awards.

## Identity and changes

Strip order is mathematical data: expansion depends on which ordinary symbols share a four-row window with a wild. Change `mathVersion` whenever modifying strips, paths, paytable, allowed stakes, or policies. The compiled fingerprint captures the canonical game and policy configuration.

For example:

```json
"gamble": { "rulesVersion": "higher-card-v1", "maximumAttempts": 5, "maximumPayoutUnits": 1000000 }
```

All three fields are required. Only this version is supported in packages; attempts must be positive and the payout ceiling at least two units. Rule selection and both limits contribute to the fingerprint. Keep the package, its fingerprint and the engine binary identified by `engineBuildId` together for release testing and replay. A changed variant needs its own release identity and review.

To select complete-round composition, add:

```json
"round": { "rulesVersion": "spin-gamble-round-v1" }
```

`rulesVersion` is required. This example selects the legacy profile; schema 2 also supports `modular-gamble-round-v2`. With round rules configured, the engine evaluates one spin and offers its entire capped payout for gambling only when an eligible `gamble` is configured. Otherwise gameplay completes immediately. Collection or terminal gamble resolution completes the round; a new round is a separate operation. The spin cap and gamble maximum retain their existing distinct scopes.

The round rules contribute to the fingerprint only when configured. Missing or null `round` preserves existing identities and disables `RoundEngine` use; the standalone APIs remain available. `GameDefinitionBuilder.RoundRules` provides the equivalent C# opt-in and is preserved when copying a definition. See [complete rounds](rounds.md) for the action API, public view, and replay contracts.

See [gamble modules](gamble-modules.md) for the complete schema 2 example, supported trigger/funding types, registration, and compatibility rules. Schema 2 keeps the spin `profile` as `slot-engine-v1`; the separate round version identifies its composition.

Cascade, refill, free-spin, and feature-multiplier settings are outside this profile. Unknown JSON properties are rejected.
