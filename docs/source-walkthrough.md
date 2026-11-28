# Source walkthrough

Start with [SlotEngine.cs](../src/Talgha.SlotEngine/SlotEngine.cs), the public `ISlotEngine` facade. Use Apply for complete rounds, Present and ValidateState for saved rounds, and Evaluate for standalone spins. The single-spin implementation lives in [SpinCalculator.cs](../src/Talgha.SlotEngine/Spins/SpinCalculator.cs). Request and archived-result checks live in [Spins/Validation](../src/Talgha.SlotEngine/Spins/Validation); board, award, and scatter-output validators live beside the corresponding feature behavior.

The facade delegates round progression to [RoundEngine.cs](../src/Talgha.SlotEngine/Rounds/RoundEngine.cs) through the narrower `IRoundEngine` contract, also inherited by `ISlotEngine`. The [Rounds](../src/Talgha.SlotEngine/Rounds) folder owns actions, round state, lifecycle decisions, public projection, restoration, and replay. It delegates spin calculations to `SpinCalculator` and card mechanics to [HigherCardGamble.cs](../src/Talgha.SlotEngine/Gambles/HigherCardGamble.cs). The [round guide](rounds.md) explains the private-state/public-view boundary and opt-in rule selection.

For replaceable gambles, [IGambleModule.cs](../src/Talgha.SlotEngine/Gambles/Modules/IGambleModule.cs) defines the module boundary and [GambleModule.cs](../src/Talgha.SlotEngine/Gambles/Modules/GambleModule.cs) supplies typed codecs. [ModularGambleRound.cs](../src/Talgha.SlotEngine/Rounds/ModularGambleRound.cs) composes the spin and optional feature. [GambleFeature.cs](../src/Talgha.SlotEngine/Gambles/Configuration/GambleFeature.cs) combines module, trigger, and funding rules. See [gamble modules](gamble-modules.md).

[GamePackageLoader.cs](../src/Talgha.SlotEngine/Configuration/GamePackageLoader.cs) reads strict JSON, and [GamePackageCompiler.cs](../src/Talgha.SlotEngine/Configuration/GamePackageCompiler.cs) constructs the immutable [GameDefinition](../src/Talgha.SlotEngine/Definitions/GameDefinition.cs). The configuration and definition validators reject invalid references and unsafe payout bounds before a spin is evaluated.

[ReelStripGridGenerator.cs](../src/Talgha.SlotEngine/Grid/ReelStripGridGenerator.cs) draws one stop for each reel and builds the original [SymbolBoard](../src/Talgha.SlotEngine/Grid/SymbolBoard.cs). The [Wilds](../src/Talgha.SlotEngine/Wilds) folder handles expansion and substitution. [PaylineWinEvaluator.cs](../src/Talgha.SlotEngine/Wins/PaylineWinEvaluator.cs) chooses a line award, and [Scatters](../src/Talgha.SlotEngine/Scatters) evaluates independent original-board scatter counts.

[SpinEvaluation.cs](../src/Talgha.SlotEngine/Spins/SpinEvaluation.cs) describes the complete outcome. [SpinResultSerializer.cs](../src/Talgha.SlotEngine/Spins/SpinResultSerializer.cs) provides strict result JSON, while [Randomness](../src/Talgha.SlotEngine/Randomness) contains draw recording and replay.

The simulator's [Commands](../tools/Talgha.SlotEngine.Simulator/Commands), [Statistics](../tools/Talgha.SlotEngine.Simulator/Statistics), and [Reporting](../tools/Talgha.SlotEngine.Simulator/Reporting) keep argument parsing, experiment execution, accumulation, and presentation separate. The packaged [TutorialExample.cs](../samples/TutorialExample.cs) is compiled into the simulator and tested again as a NuGet consumer.

The browser demo and its tests have moved into the independent `Talgha.SlotRuntime` solution. See [runtime extraction](runtime-extraction.md) for the new boundaries and local launch command.

The [release-math tool](../tools/Talgha.SlotEngine.ReleaseMath) performs deliberate enumeration against a selected engine assembly. It is built separately from the solution so a normal verification run does not select or rebuild a frozen release under analysis. See the [math guide](simulation-and-math.md) for its invocation.

The [runtime contract](runtime/integration-contract.md), [API examples](runtime/api-examples.md), and [player journey](runtime/player-journey.md) describe proposed production integration. They are grouped under `docs/runtime` to distinguish them from the implemented engine and demo.
