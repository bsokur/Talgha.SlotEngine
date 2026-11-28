# Gin & Sunrise engine execution route

This diagram follows only the engine, using `samples/GinAndSunriseGame.json`, stake **400**, and fixed reel stops **[16, 22, 42, 19, 5]**. All indexes are zero-based. Source paths in diagram nodes are relative to `src/Talgha.SlotEngine/` unless explicitly stated otherwise.

Verified outcome: **27 line awards totaling 67,920**, scatter payouts **800 + 0**, final gross payout **68,720**, no spin cap. Game construction precedes evaluation. Serialization and replay are optional operations after or around evaluation.

## 00 — Entire route

```mermaid
flowchart TD
 A["PREPARATION · page 01<br/>samples/GinAndSunriseGame.json<br/>GamePackageLoader.cs → GamePackageCompiler.cs<br/>GameDefinitionBuilder.cs → GameDefinition.cs"]
 B["ENTRY · page 02<br/>ISlotEngine.cs / SlotEngine.cs: Evaluate<br/>game + SpinRequest 400 units + FixedReelStops<br/>example ID: gin-and-sunrise/example-1"]
 C["VALIDATE INPUT · page 02<br/>Spins/Validation/SpinRequestValidator.cs<br/>non-null inputs; allowed stake; nonblank ID"]
 D["GENERATE · page 02<br/>Randomness/DrawSequence.cs<br/>Grid/ReelStripGridGenerator.cs<br/>5 draws → stops 16,22,42,19,5 → 20 cells"]
 E["VALIDATE GRID · page 02<br/>Grid/SymbolBoardValidator.cs<br/>5 reels × 4 rows; symbols and stops valid"]
 F["EXPAND · page 03<br/>Wilds/ExpandingWildPolicy.cs<br/>wild 9 expands reels 1,2,3<br/>original board preserved"]
 G["LINES · page 03<br/>Wins/PaylineWinEvaluator.cs<br/>40 lines → 27 possible line targets on this board<br/>27 selected awards → 67,920"]
 H["VALIDATE LINES · page 03<br/>Wins/WinAwardValidator.cs"]
 I["SCATTERS · page 04<br/>Scatters/GridScatterPolicy.cs<br/>ORIGINAL board: symbol 10 → 800; symbol 11 → 0<br/>Scatters/ScatterResultValidator.cs"]
 J["TOTAL AND RETURN · page 04<br/>SlotEngine.cs + Limits/NoWinLimit.cs<br/>67,920 + 800 = 68,720; cap adjustment 0<br/>Spins/SpinEvaluation.cs"]
 A --> B --> C --> D --> E --> F --> G --> H --> I --> J
 E -. "preserved original board" .-> I
 J -. "optional after return" .-> K["ARCHIVE / REPLAY · page 04<br/>Spins/SpinResultSerializer.cs<br/>Randomness/RecordingDrawSource.cs / ReplayDrawSource.cs"]
```

## 01 — Configuration and translation

```mermaid
flowchart TD
 A["samples/GinAndSunriseGame.json<br/>game gin-and-sunrise; math 1.0.0<br/>5 strips × 48 symbols; 4 rows; 40 lines<br/>symbols 1–11; stakes 40,80,200,400,800,2000,4000"]
 A --> B["Configuration/GamePackageLoader.cs: Load<br/>nonblank; max 2,000,000 chars<br/>strict camelCase JSON; depth 32<br/>reject duplicate/unknown/missing required fields"]
 B --> C["Configuration/Packages/GamePackage.cs<br/>data-only transport model<br/>nested: PaylinePackage.cs, AwardPackage.cs<br/>WildPackage.cs, ExpandingWildPackage.cs<br/>ScatterPackage.cs, GambleFeaturePackage.cs"]
 C --> D["Configuration/GamePackageCompiler.cs: Compile<br/>schema 1; profile slot-engine-v1<br/>gin-and-sunrise layout requires 5 × 4 and 40 lines<br/>validate package shape and supported rules"]
 D --> E["Map data into Definitions types<br/>integer → SymbolId.cs<br/>symbol arrays → ReelStrip.cs<br/>ID + row path → Payline.cs<br/>symbol/count/multiplier → PaytableEntry.cs<br/>allowed stakes → BetDefinition.cs"]
 E --> F["Configuration/GamePolicies.cs<br/>Wins = PaylineWinEvaluator<br/>Substitution = OrdinaryWildSubstitution: 9 → 1..8<br/>Selection = HighestPayingAward: no explicit priority"]
 F --> G["Remaining compiled policies<br/>GridScatterPolicy: rules for 10 and 11<br/>ExpandingWildPolicy: symbol 9, reels 1,2,3<br/>NoWinLimit: no winLimitMultiplier in JSON<br/>GambleFeature: higher-card module, any-win trigger, spin-payout funding"]
 G --> H["Configuration/GameDefinitionBuilder.cs: Build<br/>Definitions/GameDefinition.cs constructor<br/>capture immutable symbols, strips, lines and paytable"]
 H --> I["Definitions/Validation/GameDefinitionValidator.cs<br/>valid identities/dimensions/references<br/>unique symbols, line IDs and paths, award keys<br/>valid counts; nondecreasing paytable multipliers"]
 I --> J["Definitions/GameDefinition.cs<br/>FrozenDictionary keyed by SymbolId + match count<br/>default generator: ReelStripGridGenerator<br/>Wins.GetPayingSymbols → sorted 1..9"]
 J --> K["Configuration/GameDefinitionFingerprint.cs: Compute<br/>canonical JSON of rules, data and component keys<br/>include gamble configuration when supplied<br/>SHA-256 → uppercase hex fingerprint"]
 K --> L["Configuration/Validation/GameConfigurationValidator.cs<br/>validate components, stakes and symbol roles<br/>require an eligible wild source on configured reels<br/>compute ordinary and scatter bounds and cap for each stake"]
 L --> M["Immutable validated GameDefinition ready<br/>reused across Evaluate calls<br/>symbol IDs retain numeric identity; no asset mapping"]
 B -. "invalid" .-> X["Reject construction; Evaluate cannot start"]
 D -. "invalid" .-> X
 I -. "invalid" .-> X
 L -. "invalid" .-> X
```

## 02 — Request, draws and original board

```mermaid
flowchart TD
 A["Spins/SpinRequest.cs<br/>EvaluationId = gin-and-sunrise/example-1<br/>StakeUnits = 400; no currency conversion"]
 B["Randomness/FixedReelStops.cs constructor<br/>capture stops 16,22,42,19,5<br/>require 5 stops; each in range 0..47<br/>implements IRandomDrawSource.cs"]
 A --> C["ISlotEngine.cs → SlotEngine.cs: Evaluate<br/>GameDefinition + SpinRequest + IRandomDrawSource"]
 B --> C
 C --> D["Spins/Validation/SpinRequestValidator.cs: Validate<br/>game/request non-null; ID nonblank<br/>Definitions/BetDefinition.cs: Allows 400 = true<br/>SlotEngine.cs also checks source non-null"]
 D --> E["Randomness/DrawSequence.cs constructor<br/>bind evaluation ID + source; ordinal starts at 0"]
 E --> F["Grid/IGridGenerator.cs → ReelStripGridGenerator.cs<br/>Generate: loop reels 0..4<br/>Next purpose initial/reel/r, upperBound 48"]
 F --> G["Randomness/DrawSequence.cs: Next<br/>check positive bound and ordinal overflow<br/>Randomness/DrawRequest.cs:<br/>evaluation ID + ordinal + purpose + bound"]
 G --> H["Randomness/FixedReelStops.cs: Next<br/>ordinal selects reel; validate purpose and bound<br/>return stop at ordinal"]
 H --> I["Randomness/DrawSequence.cs<br/>validate 0 ≤ value < 48<br/>advance ordinal only after successful draw"]
 I --> J["Draw transcript<br/>0 · initial/reel/0 · bound 48 → 16<br/>1 · initial/reel/1 · bound 48 → 22<br/>2 · initial/reel/2 · bound 48 → 42<br/>3 · initial/reel/3 · bound 48 → 19<br/>4 · initial/reel/4 · bound 48 → 5"]
 J --> K["Grid/ReelStripGridGenerator.cs<br/>each reel: read 4 successive symbols, wrap at 48<br/>symbol = strip at stop + row modulo 48<br/>reel 0: 8,7,3,10 · reel 1: 9,4,8,4<br/>reel 2: 9,2,2,11 · reel 3: 10,2,7,9<br/>reel 4: 2,7,2,10"]
 K --> L["Grid/SymbolInstance.cs + Definitions/SymbolId.cs<br/>cell ID = reel × 4 + row<br/>cell identity differs from symbol identity<br/>cell 12 at position 3,0 holds symbol 10"]
 L --> M["Grid/SymbolBoard.cs constructor<br/>20 immutable cells in reel-major order<br/>positive dimensions; unique nonnegative IDs<br/>indexer maps reel,row → Cells at reel × 4 + row"]
 M --> N["Grid/GeneratedGrid.cs<br/>Grid + immutable ReelStops<br/>Original board rows, reels 0..4:<br/>8  9  9  10  2<br/>7  4  2   2  7<br/>3  8  2   7  2<br/>10 4 11   9 10"]
 N --> O["Grid/SymbolBoardValidator.cs<br/>board exists; 5 × 4; all symbols declared<br/>exactly 5 initialized stops; stops in strip range"]
 O --> P["Continue at page 03<br/>five draws total; later math consumes no draws"]
 D -. "invalid" .-> X["Throw; no SpinEvaluation returned"]
 H -. "request mismatch" .-> X
 I -. "out of range" .-> X
 O -. "invalid output" .-> X
```

## 03 — Expansion and all line awards

```mermaid
flowchart TD
 A["SlotEngine.cs<br/>game.ExpandingWilds.Apply original board"]
 A --> B["Wilds/ExpandingWildPolicy.cs: Apply<br/>ContainsWild stops at the first hit on each eligible reel<br/>Copy cells only if a reel expands<br/>Visible wild positions: 1,0 and 2,0 and 3,3"]
 B --> C["Replace all symbols on eligible reels with 9<br/>preserve IDs; original board unchanged<br/>Wilds/WildExpansion.cs: Grid + ExpandedReels 1,2,3"]
 C --> D["Evaluated board rows:<br/>8  9  9  9  2<br/>7  9  9  9  7<br/>3  9  9  9  2<br/>10 9  9  9 10<br/>cell 12: original 10 → evaluated 9"]
 D --> E["Wins/IWinEvaluator.cs → PaylineWinEvaluator.cs<br/>Evaluate: lineStake = 400 / 40 = 10<br/>for each of 40 lines, clear candidates"]
 E --> TARGET{"CollectCandidatesForLine<br/>First symbol on this line?"}
 TARGET -->|"ordinary paying symbol"| F["Try the first symbol as target<br/>CountMatchesWithSubstitution starts at reel 0<br/>Definitions/Payline.cs Rows selects one row per reel<br/>Grid/SymbolBoard.cs indexer retrieves actual symbol"]
 TARGET -->|"wild 9"| W["Try each paying target 1..9 in order<br/>Include the wild's own paytable entries"]
 W --> G
 TARGET -->|"scatter 10 or 11"| N
 F --> G{"actual == target?"}
 G -->|"yes"| H["Increment match count"]
 G -->|"no"| I["Wilds/ISymbolSubstitutionPolicy.cs<br/>OrdinaryWildSubstitution.cs: CanSubstitute<br/>actual is 9 AND target belongs to 1..8"]
 I -->|"true"| J["PaylineWinEvaluator.cs<br/>verify actual and target declared in SubstitutionSymbols"]
 J --> H
 I -->|"false"| K["Stop consecutive matching"]
 H -->|"more reels"| G
 H -->|"end of line"| K
 K --> L["Definitions/GameDefinition.cs: FindAward<br/>lookup target + match count<br/>if absent, search decreasing counts; none → no candidate"]
 L --> M["Wins/WinAward.cs candidate<br/>checked payout = lineStake × paytable multiplier<br/>Grid/GridPosition.cs: first awarded-count line cells<br/>WildPositions: contributing actual symbol != target<br/>substitution does not rewrite symbols"]
 M --> N["Repeat for remaining targets<br/>Wins/IAwardSelectionPolicy.cs<br/>HighestPayingAward.cs: Select<br/>payout descending, count descending,<br/>priority then symbol ID ascending"]
 N --> O["PaylineWinEvaluator.cs<br/>selected award must be unchanged candidate or null<br/>add at most one award per line; repeat all 40 lines"]
 O --> P["Concrete examples<br/>line 0 rows 0,0,0,0,0 → 8,9,9,9,2<br/>target 8: count 4, multiplier 180 → 1,800<br/>positions 0,0;1,0;2,0;3,0; last three are wild<br/>line 2 → 7,9,9,9,7: 5 × symbol 7 → 6,000<br/>line 1 starts scatter 10: no ordinary award"]
 P --> Q["ALL 40 LINE RESULTS<br/>symbol 8, count 4: lines 0,4,8,10,12,16,20,<br/>24,26,28,30,34,36 → 13 × 1,800 = 23,400<br/>symbol 7, count 5: 2,6,14,18,22,32,38<br/>→ 7 × 6,000 = 42,000<br/>symbol 3, count 4: 3,7,15,19,23,33,39<br/>→ 7 × 360 = 2,520"]
 Q --> R["No award on 13 lines:<br/>1,5,9,11,13,17,21,25,27,29,31,35,37<br/>27 WinAwards; aggregate = 67,920"]
 R --> S["Wins/WinAwardValidator.cs<br/>initialized awards; positive amounts; paying symbols<br/>unique in-bounds positions<br/>wild positions belong to award and declared roles<br/>aggregate ≤ Wins.MaximumBasePayout<br/>Gin & Sunrise bound = 400 × 1200 = 480,000"]
 S --> T["Continue at page 04<br/>original board retained for scatter counting"]
```

## 04 — Scatters, payout, result and replay

```mermaid
flowchart TD
 A["SlotEngine.cs<br/>Scatters.Evaluate game, ORIGINAL grid, stake 400"]
 A --> B["Scatters/IScatterEvaluator.cs → GridScatterPolicy.cs<br/>loop ScatterRule.cs independently for symbols 10,11<br/>scan reel then row; add exact symbol positions<br/>AtMostOnePerReel = true: break rows after first match"]
 B --> C["Scatters/ScatterThreshold.cs<br/>choose last threshold with MinimumCount ≤ count<br/>3 → 2× total stake; 4 → 10×; 5 → 50×<br/>no threshold → zero multiplier"]
 C --> D["Scatters/ScatterResult.cs<br/>symbol 10: positions 0,3;3,0;4,3<br/>count 3 → checked 400 × 2 = 800<br/>symbol 11: position 2,3<br/>count 1 → 0<br/>both results returned, including zero payout"]
 D --> E["Scatters/ScatterResultValidator.cs<br/>initialized results; declared unique symbols<br/>nonnegative counts/payouts; distinct valid positions<br/>count matches positions; zero count implies zero payout<br/>positions prove ORIGINAL scatter symbols<br/>aggregate ≤ stake × declared scatter bound"]
 E --> F["SlotEngine.cs<br/>Add the subtotals returned by both ValidateAndTotal calls<br/>checked 67,920 + 800 = 68,720"]
 F --> G["Definitions/StakePayoutLimits.cs<br/>compiled cap at stake 400 is null<br/>Gin & Sunrise JSON has no spin cap"]
 G --> H["SlotEngine.cs<br/>null cap → TotalPayoutUnits = RawPayoutUnits<br/>68,720 total; CapAdjustmentUnits = 0<br/>individual base awards remain unchanged"]
 G -. "other game configuration only" .-> ALT["Limits/TotalStakeWinLimit.cs<br/>checked stake × multiplier; require positive cap<br/>total = min raw, maximum; adjustment = raw - total<br/>NOT active in Gin & Sunrise"]
 H --> I["Spins/SpinEvaluation.cs — RETURN<br/>EvaluationId gin-and-sunrise/example-1; GameId gin-and-sunrise<br/>MathVersion 1.0.0; GameFingerprint<br/>EngineVersion; RulesVersion slot-engine-v1; EngineBuildId<br/>StakeUnits 400; InitialStops 16,22,42,19,5<br/>OriginalGrid + EvaluatedGrid; ExpandedReels 1,2,3<br/>27 LineAwards; 2 ScatterAwards<br/>Raw 68,720; Total 68,720; Adjustment 0"]
 I --> END["Evaluate ends here<br/>gross payout; no balance or stake deduction<br/>Gambles/HigherCardGamble.cs is a separate operation<br/>GambleRules maximum is NOT the spin cap"]
 I -. "optional caller invocation" .-> J["Spins/SpinResultSerializer.cs: Serialize / Deserialize<br/>strict full-result JSON<br/>validate identities, boards, arrays and accounting<br/>itemized awards must equal raw payout<br/>deserialization does not verify game math"]
 R["OPTIONAL DRAW RECORDING<br/>Randomness/RecordingDrawSource.cs wraps FixedReelStops<br/>memoize by evaluation ID + ordinal; reject changed request<br/>Snapshot → RecordedDraw.cs array: request + value"]
 R -. "used as draws input on page 02" .-> K["Randomness/ReplayDrawSource.cs<br/>same evaluation ID, ordinal, purpose and bound required<br/>missing/mismatched recording → throw<br/>no new randomness"]
 K --> L["Call SlotEngine.Evaluate again<br/>same GameDefinition + SpinRequest + replay source<br/>reconstruct identical boards and awards"]
 L --> M["Caller compares results<br/>verified fixture: 5 recorded draws<br/>400 stake → 68,720 payout"]
```

