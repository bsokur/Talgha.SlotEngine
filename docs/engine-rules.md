# Gin & Sunrise game rules

These rules describe [Gin & Sunrise 1.0.0](../samples/GinAndSunriseGame.json), a five-reel, four-row game with 40 fixed paylines.

## Board and stake

There are five independent ordered strips and four visible rows. One uniform stop selects the top cell on each reel. Subsequent cells use consecutive strip positions, wrapping at the strip end. Reel and row indices in configuration and results start at zero.

Every spin activates all 40 distinct line paths from the package. A path selects one row on each reel. Total stake divides exactly by 40 to give the line stake. Accepted total stakes are 40, 80, 200, 400, 800, 2,000, and 4,000 integer units. The engine never rounds a fractional line stake.

## Symbols

| IDs | Role |
| --- | --- |
| 1–8 | Ordinary paying symbols; intended for fruit-style presentation |
| 9 | Wild and independently paying line symbol |
| 10 | First scatter |
| 11 | Second scatter |

Presentation names and artwork belong to the game client; the package's numeric IDs are stable math identifiers.

A visible wild on reels 1, 2, or 3 expands that whole reel to wild before line evaluation. Expansion always occurs when eligible, without requiring a preliminary win. Wilds on reels 0 and 4 remain ordinary single-cell wilds. Original and expanded boards are both returned.

Wilds substitute for symbols 1–8 on paylines. They never substitute for scatters. Natural wild sequences also qualify for the wild's own paytable entries.

## Line awards

Paylines evaluate left to right, starting at reel zero. Qualifying lengths are three, four, and five. Multipliers in the package multiply the line stake. For each represented symbol, the longest qualifying configured match is considered; only the highest-paying candidate is awarded on that line. Equal payouts prefer the longer match, then the lower symbol ID. An all-wild prefix therefore competes fairly with substituted ordinary-symbol awards.

Different paylines can all pay in the same spin. The precise 40 paths and integer multipliers are the source of truth in the package. Paths are arranged in pairs related by vertical reflection; they include horizontal, diagonal, zigzag, and stepped patterns.

## Scatter awards

Count each scatter type independently on the **original board**, before wild expansion. At most one occurrence of each scatter type per reel counts. The package's strip arrangement meets that restriction in every four-row window.

For each scatter symbol, three, four, or five qualifying reels pay 2×, 10×, or 50× the **total stake**, respectively. Only its highest reached threshold pays. Both scatter types can pay together, alongside line wins. Expansion never hides an earned scatter award.

## Payout and completion

Raw payout is the sum of all line and scatter awards. Gin & Sunrise configures no payout cap. The engine supports an explicitly configured spin cap for another package and reports any reduction separately.

Each calculation finishes in one call and uses exactly five bounded random draws for this game. Expansion, line evaluation, and scatter counting consume no additional randomness.

There are no free spins, retriggers, cascades, gravity, refill, collection multipliers, jackpots, or bonus purchases. Gin & Sunrise enables the optional [higher-card gamble](higher-card-gamble.md) after a winning spin. The host debits one total stake. It credits the spin payout once when collected directly, or settles the separate gamble outcome if the player commits that payout.

## Math status

The strips and paytable are original custom math with independently calculated theoretical RTP of 96.000602353%. See [simulation and math](simulation-and-math.md) for validation and limitations. A change to strip order, symbols, paths, multipliers, expansion, or scatter rules requires a new math version and fresh analysis.
