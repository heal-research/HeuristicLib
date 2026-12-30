# Algorithms

Choose a search strategy, then check its [required operators and defaults](/reference/algorithms).

## Choose a starting point

Select an algorithm to follow one decision through a worked example.

| Algorithm                                                                 | Use it when                                                                                |
| ------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------ |
| [`RandomSearch`](/reference/algorithms#randomsearchdefaults)              | You want to know whether another algorithm beats independent random candidates             |
| [`HillClimber`](../algorithms/hill-climber)                               | A meaningful local mutation exists and a fast baseline is useful                           |
| [`GeneticAlgorithm`](../algorithms/genetic-algorithm)                     | A population and recombination can explore a broad search space                            |
| [`OffspringSelectionGeneticAlgorithm`](../algorithms/offspring-selection) | You want to screen children against their parents                                          |
| [`AlpsGeneticAlgorithm`](/examples/age-layers)                            | A population converges too early and newcomers need time to improve                        |
| [`IslandGeneticAlgorithm`](/examples/islands)                             | Several populations should explore on their own and share good candidates                  |
| [`EvolutionStrategy`](../algorithms/evolution-strategy)                   | You want to select survivors from mutated children, optionally including parents           |
| [`CMAEvolutionStrategy`](../algorithms/cma-es)                            | You are optimizing real vectors whose variables depend on each other or differ in scale    |
| [`ParticleSwarmOptimization`](../algorithms/particle-swarm)               | You are optimizing bounded real vectors and want to control how fast good positions spread |
| [`NSGA2`](../algorithms/nsga-ii)                                          | The problem has competing objectives and you want a diverse Pareto front                   |

Start with a simple baseline. Compare repeated runs under the [same evaluation budget](/examples/compare-algorithms#give-every-algorithm-the-same-budget), especially when generations differ in cost.

## Choose a construction form

All three forms create a reusable record with the same defaults. Use `with` to change a setting on a copy.

| Form                               | Use it when                                                                          | What the caller supplies                                                           |
| ---------------------------------- | ------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------- |
| Constructor and object initializer | You need an exact generic type or want every configured member visible as a property | Generic type arguments and every required operator                                 |
| `Create(...)`                      | You chose the required operators and want their types inferred                       | Required operators, followed by any algorithm setting overrides                    |
| `For(...)`                         | A problem or search space recommends some or all required operators                  | A problem or search space, followed by any operator or algorithm setting overrides |

Construct `CMAEvolutionStrategy` and `ParticleSwarmOptimization` directly. They need no operators and have no `Create` or `For` factory.

## Configure a genetic algorithm

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorDocumentationSpecs.cs#genetic-algorithm-operators{csharp}

`Create` infers the candidate type from the operators. [Follow one generation](../algorithms/genetic-algorithm) to see where each operator runs. An optional `Refiner` runs between mutation and evaluation. A `Terminator` can stop the run after any generation.

## Use operator recommendations

Let the problem supply operators when it has suitable defaults.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/AlgorithmDocumentationSpecs.cs#recommended-operators{csharp}

For each required operator, `For(problem, ...)` checks these sources in order:

1. The operator argument passed to `For(...)`.
2. A recommendation from the problem.
3. A recommendation from the problem's search space.

Each source can decline. `For(searchSpace, ...)` skips the problem. If any required operators remain missing, `InvalidOperationException` lists them.

### Built-in recommendations

| Source                     | Creator                    | Crossover                    | Mutator            |
| -------------------------- | -------------------------- | ---------------------------- | ------------------ |
| `PermutationSearchSpace`   | `RandomPermutationCreator` | `EdgeRecombinationCrossover` | `InversionMutator` |
| `TravelingSalesmanProblem` | none                       | `OrderCrossover`             | none               |

Here the problem supplies order crossover, overriding the search space. The space supplies random creation and inversion mutation.

Only required operators use recommendations. For example, `EvolutionStrategy.Crossover` stays `null` unless supplied. [Algorithm defaults](/reference/algorithms#defaults) apply to optional settings.

A problem or search space of your own can recommend operators too. [Write an algorithm](/extend/writing-algorithms#recommend-operators) shows the contract.

Override any choice your experiment depends on.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/AlgorithmDocumentationSpecs.cs#override-operator{csharp}

## Run it

For the final state alone, call `RunToCompletionAsync`.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/AlgorithmDocumentationSpecs.cs#run-algorithm{csharp}

Stream states to inspect progress.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/AlgorithmDocumentationSpecs.cs#stream-algorithm{csharp}

Each call starts a fresh run. See [Algorithm runs](/guide/execution/running-algorithms) for cancellation, budgets and reproducibility.

## When to refresh scores {#reevaluation}

If travel times change, a surviving route can have a stale score. Set a [trigger](/reference/glossary#trigger) to reevaluate parents before selection.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#reevaluate-parents{csharp}

<Reevaluation>

Each step scores 19 children, because one elite keeps its place in the population of 20. The initial population does not advance the trigger, so an interval of two adds parent evaluations at steps 2 and 4.

</Reevaluation>

These extra calls consume the evaluation budget. For an `IDynamicProblem` from `HEAL.HeuristicLib.Experimental`, use `Trigger.OnChange(Clock.FromEpoch(problem))` to refresh only after a change. For a custom version number, pass [a clock of your own](/extend/observations-and-clocks#a-clock-of-your-own) to `Trigger.OnChange`. Check that any cache also invalidates old scores. See [reevaluation by algorithm](/reference/algorithms#reevaluate-retained-candidates) for supported algorithms, trigger sharing and exceptions.

## How a hill climber chooses a neighbor

`FirstImprovement` stops after the first improving batch. `BestImprovement` checks all batches. [Compare both rules](../algorithms/hill-climber) on identical scores. In a real run, changing batches can also change the [random streams](../execution/randomness#streams-that-algorithms-pass-to-operators). The neighbors are drawn from a mutator, or come from a [neighborhood](../algorithms/hill-climber#search-with-moves) when the search should try every small change of one kind.

<script setup>
import Reevaluation from "../../.vitepress/theme/figures/Reevaluation.vue";
</script>

## CMA-ES for variables that move together {#cma-es}

The [CMA-ES walkthrough](../algorithms/cma-es) shows how six samples follow the valley along `y = x + 1`. Here is the code behind that figure.

### Run the example

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/CMAEvolutionStrategyDocumentationSpecs.cs#cma-es-imports{csharp}

A step across the valley costs a million times more than a step along it.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/CMAEvolutionStrategyDocumentationSpecs.cs#cma-es-problem{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/CMAEvolutionStrategyDocumentationSpecs.cs#cma-es-run{csharp}

The run converges to the optimum at (1, 2) and ends by itself after fewer than 300 generations of six candidates.

### Choose where it starts

To start near a known solution, replace the random starting point and reduce the step sizes.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/CMAEvolutionStrategyDocumentationSpecs.cs#cma-es-start{csharp}

`InitialStepSizes` accepts one value or one per variable. Aim to start within three steps of the optimum. For unbounded variables, supply both an explicit step size and a custom creator.

### Choose the population size

If seeds lead to different optima or scores are noisy, try doubling `PopulationSize`. Difficult high-dimensional problems may also need more than 1,000 generations.

### Know when it ends

Inspect `StopReason` on the last state. The reasons follow the termination criteria of Hansen (2016, Appendix B.3).

| Reason               | Meaning                                                                                          |
| -------------------- | ------------------------------------------------------------------------------------------------ |
| `Converged`          | The standard deviation of every variable fell below 1e-12 of its initial value                   |
| `EqualBest`          | The best candidates of many generations in a row had equal quality, as on a constant function    |
| `PrecisionExhausted` | A step has become too small to change the mean in double precision                               |
| `IllConditioned`     | The condition number of the covariance matrix exceeded 1e14, or the matrix became unusable       |
| `Diverged`           | The samples spread 10,000 times wider than at the start, so the initial steps were far too small |

External limits such as a budget or `MaximumGenerations` leave `StopReason` null. CMA-ES never restarts automatically and cannot certify a global optimum.

### Know what the state holds

The population holds only the latest bounded samples. [Track improvements](/examples/cookbook#record-improvements) to keep the best across generations. To resume with the learned `Distribution`, pass the last state as `initialState` and change the seed to avoid repeating draws.

## Let the search find its step sizes {#self-adaptation}

<span id="use-the-self-adaptive-evolution-strategy"></span>
<span id="add-self-adaptation-to-any-algorithm"></span>

For variables on different scales, [evolve a step size per coordinate](/examples/self-adaptation) with an evolution strategy or a genetic algorithm. This requires the Experimental package.

## Keep exploring with age layers {#age-layers}

When established candidates crowd out newcomers, [group candidates by age](/examples/age-layers).

## Search on several islands {#islands}

When one population settles too early, [evolve several islands](/examples/islands) that exchange their best candidates now and then.

## Compare algorithms fairly

Use the same instances, seed schedule and evaluation budget. Include a baseline and reserve separate instances for final evaluation. [Compare two algorithms](/examples/compare-algorithms) or [repeat a configuration](../execution/experiments#repeat-a-configuration).

## Custom algorithms

Most domain customization belongs in a problem or operator. Create an algorithm only when the state transition or control flow itself is new. Read [Writing algorithms](/extend/writing-algorithms) before implementing one.

## Next steps

- [Algorithm runs](/guide/execution/running-algorithms) covers streaming, cancellation and budgets.
- [Advanced concepts](/guide/advanced) explains how to change an existing search and measure the effect.

## References

- Hansen, N. (2016). [The CMA evolution strategy: A tutorial](https://arxiv.org/abs/1604.00772). arXiv:1604.00772.
