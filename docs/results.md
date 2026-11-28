# Completed spin results

`SpinEvaluation` represents one complete immutable outcome. It does not contain a continuation, bonus state, or partial-grid history.

| Field | Meaning |
| --- | --- |
| `EvaluationId` | Host-assigned request identifier |
| `GameId`, `MathVersion`, `GameFingerprint` | Exact game identity |
| `EngineVersion`, `RulesVersion` | Engine and mathematical contract versions |
| `EngineBuildId` | Engine assembly module version ID; absent in older archives. Preserve the corresponding binary with the tested package. |
| `StakeUnits` | Total stake for this spin |
| `InitialStops` | One selected top-row strip index per reel |
| `OriginalGrid` | Stopped board before expansion, with the configured number of rows |
| `EvaluatedGrid` | Board used to evaluate line wins |
| `ExpandedReels` | Zero-based reel indices replaced by wilds |
| `LineAwards` | Selected line wins with symbol, match count, multiplier, payout, and contributing positions |
| `ScatterAwards` | Independent results with scatter symbol, count, original positions, and payout |
| `RawPayoutUnits` | Sum of every line and scatter award |
| `TotalPayoutUnits` | Amount payable after an explicit cap, if any |
| `CapAdjustmentUnits` | Raw payout minus total payout |

A scatter result may have zero payout when its count does not reach a threshold. Never combine counts from different scatter symbols. Its positions refer to the original board.

`SymbolBoard` stores each cell at `reel * RowCount + row`. Use `board[reel, row]` to access it. Expansion retains every cell ID and every symbol outside the listed reels. Each listed reel must originally contain the wild that fills it. A reel already filled with that wild can appear in `ExpandedReels`.

## Reconciliation

`sum(LineAwards.BasePayoutUnits) + sum(ScatterAwards.BasePayoutUnits) == RawPayoutUnits`

`RawPayoutUnits - CapAdjustmentUnits == TotalPayoutUnits`

The itemized wins are gross values before the cap. For direct settlement, credit `TotalPayoutUnits` once. When the player commits the payout to a [higher-card gamble](higher-card-gamble.md), hold it pending and settle the gamble outcome once.

## Persistence and replay

Write completed results with `SpinResultSerializer.Serialize`. Read trusted archives with `DeserializeTrusted(json)`, which supports every result size the writer produces. For external input, `Deserialize(json)` enforces a two-million-character limit. Use `Deserialize(json, maxCharacters)` to set an explicit budget. All three readers check identity, board-relative evidence and payout accounting.

For verification, retain the exact game package and use `ReplayDrawSource` to recompute the same request. Compare the complete archive contents with `archived.HasSameEvidenceAs(repeated)`. This includes nested board cells and award arrays. The host establishes provenance and controls settlement. The [integration examples](integration.md) demonstrate this flow.

Comparison includes award/position order and the required engine build ID. A null argument returns false; otherwise both operands are validated in order. Invalid evidence throws `JsonException`.

V1 checkpoint and bonus JSON are unsupported. Retain the old engine and packages when historical replay is needed.
