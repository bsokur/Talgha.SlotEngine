# Higher-card gamble

Gin & Sunrise configures the higher-card module through `gambleFeature`, with an any-win trigger and spin-payout funding. It uses its own draws after the spin. Without a feature, configured rounds complete immediately after the spin.

## Player choices and return

Only a positive spin win that can double in full is eligible. Collect it, or choose Gamble to **commit the pending amount before seeing the dealer**. The engine allocates one dealer and four choices from a fresh standard deck, without replacement. Once the saved dealer is visible, the player must pick one of the four. Collect, Spin, another deal and reset cannot bypass that pick. Returning to the same session restores the same hand.

A higher rank doubles the pending amount, a tie keeps it, and a lower rank loses it. Ace is high; suits do not matter. A pick reveals all four choices. Every deal consumes an attempt, including ties. After a win or tie the player can collect or deal again; the host automatically credits positive winnings after the fifth attempt or if another double would exceed 1,000,000 credits.

Before commitment, a uniformly dealt player card has the same chance to rank higher or lower (24/51 each), with a 3/51 chance of a tie. Each hidden position has the same distribution. The theoretical gross return of one committed attempt on an eligible amount is `(2 × 24 + 1 × 3 + 0 × 24) / 51 = 1`. This is the return on the amount gambled, not the base slot RTP.

## Implementation and release identity

The package names `higher-card-v1`, which already implements committed dealing. This is the only supported rule. Historical hands with a different rules key require the archived engine and package that created them.

The host binds the configured rules, limits, game fingerprint and engine build to a saved session. It persists the hidden hand, five recorded draws and command receipt together before revealing the dealer. Picking and collecting draw no additional cards. Retrying a command does not pay twice. Only after a saved pick does the response expose the four choices in order, with the selected index. No public response contains the private command history.

Archive the exact game package and binaries for each tested release. A session from a different engine build, configuration or older unbound format cannot resume on this release; restore the old release with its original data to finish or replay it. The demo does not migrate existing hands, alter balances on upgrade or infer regulatory approval from these identifiers.
