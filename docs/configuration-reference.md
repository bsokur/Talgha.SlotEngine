# Configuration reference

`GamePackageLoader.Load(json)` reads a strict schema 1 game package. Unknown or duplicate properties, missing required data, and invalid rule combinations are rejected. Package loading compiles and validates immutable game data before play.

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
| `schemaVersion` | Exactly 2 |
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
| `round` | Optional object selecting `modular-gamble-round-v2`; omission allows standalone spin calculations only |
| `gambleFeature` | Registered module, settings, explicit trigger, and explicit funding; requires `round` |
| `winLimitMultiplier` | Positive whole-spin payout ceiling as a multiple of total stake; omitted means no cap |

Each scatter threshold has `minimumCount` and `totalStakeMultiplier`. The highest qualifying threshold pays; different scatter rules add independently. Scatters always evaluate the original board.

An expanding symbol must be a configured wild. Eligible reel indices are distinct and valid. The package cannot declare the same symbol as both scatter and wild. Each scatter type is distinct. With `atMostOnePerReel: true`, only the first visible occurrence of that scatter on each reel contributes to the award, scanning from the top row.

The compiler rejects undeclared symbol references, duplicate line paths, invalid row indices, incompatible wild targets, duplicate thresholds, fractional line stakes, and potential overflow at the largest allowed stake. Payout bounds include every independent scatter payout in addition to line awards.

## Identity and changes

Strip order is mathematical data: expansion depends on which ordinary symbols share a four-row window with a wild. Change `mathVersion` whenever modifying strips, paths, paytable, allowed stakes, or policies. The compiled fingerprint captures the canonical game and policy configuration.

Select complete-round composition with:

```json
"round": { "rulesVersion": "modular-gamble-round-v2" }
```

Add `gambleFeature` to offer a module after the spin. Without a feature the round completes immediately. The configured trigger, funding policy, and module determine eligibility and entitlement. See [gamble modules](gamble-modules.md) for a complete higher-card configuration.

Round rules, feature settings, and component keys participate in the fingerprint. This major release changes sample identities; it does not reinterpret existing snapshots. Keep earlier rounds with their original binary and package. The spin profile remains `slot-engine-v1` because its mathematics is unchanged.

Unknown fields, unsupported schema versions, the removed `gamble` field, and the earlier round version are rejected. Cascade, refill, free-spin, and feature-multiplier settings are outside this profile.
