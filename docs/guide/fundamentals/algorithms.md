# Algorithms

Choose an algorithm by the kind of progress you want to make. A hill climber improves one candidate, a genetic algorithm evolves a population, and NSGA-II explores tradeoffs. Check the [required operators and defaults](/reference/algorithms) before configuring a run.

## Choose a starting point

Select an algorithm to follow one decision through a worked example.

| Algorithm                                                                 | Use it when                                                                             |
| ------------------------------------------------------------------------- | --------------------------------------------------------------------------------------- |
| [`HillClimber`](../algorithms/hill-climber)                               | A meaningful local mutation exists and a fast baseline is useful                        |
| [`GeneticAlgorithm`](../algorithms/genetic-algorithm)                     | A population and recombination can explore a broad search space                         |
| [`OffspringSelectionGeneticAlgorithm`](../algorithms/offspring-selection) | Offspring should have to improve on their own parents before they are kept              |
| [`EvolutionStrategy`](../algorithms/evolution-strategy)                   | You are optimizing real valued candidates through mutation and selection                |
| [`CMAEvolutionStrategy`](../algorithms/cma-es)                            | You are optimizing real vectors whose variables depend on each other or differ in scale |
| [`NSGA2`](../algorithms/nsga-ii)                                          | The problem has competing objectives and you want a diverse Pareto front                |

`NSGA2` differs from the others in what it returns. It approximates a set of tradeoffs rather than one best candidate, and it needs a selector and replacer that understand dominance. See [Multiobjective optimization](/examples/multi-objective).

`OffspringSelectionGeneticAlgorithm` creates offspring until enough of them are better than their parents, so its generations differ in cost. See [Offspring selection](/examples/offspring-selection).

Start with the simplest algorithm that represents the search you need. A [hill climber](#how-a-hill-climber-chooses-a-neighbor) makes a useful baseline. For coupled real variables, see [CMA-ES](#cma-es). For changing scores, see [reevaluation](#reevaluation). A more elaborate method should earn its complexity through repeated experiments.

## Choose a construction form

Most built-in algorithms offer three construction forms. They create the same configuration record and none of them starts a run.

| Form                               | Use it when                                                                          | What the caller supplies                                                           |
| ---------------------------------- | ------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------- |
| Constructor and object initializer | You need an exact generic type or want every configured member visible as a property | Generic type arguments and every required operator                                 |
| `Create(...)`                      | You chose the required operators and want their types inferred                       | Required operators, followed by any algorithm setting overrides                    |
| `For(...)`                         | A problem or search space recommends some or all required operators                  | A problem or search space, followed by any operator or algorithm setting overrides |

All three forms return a reusable record. They use the same defaults for optional settings and support `with` expressions. Only `For(...)` fills in missing required operators from [recommendations](#use-operator-recommendations). It reports any missing requirements with `InvalidOperationException` during construction.

`CMAEvolutionStrategy` needs no operators and has no generic arguments, so you construct it directly. It has no `Create(...)` or `For(...)`.

## Configure a genetic algorithm

```csharp
var algorithm = GeneticAlgorithm.Create(
    new UniformDistributedCreator(),
    new UniformArithmeticCrossover { Alpha = 0.7 },
    new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
    selector: TournamentSelector.For(problem, tournamentSize: 2),
    populationSize: 50,
    maximumGenerations: 100,
    mutationRate: 0.2);
```

Algorithm owned settings such as `MaximumGenerations` describe ordinary run behavior. The operators make search policy visible and replaceable. `Create(...)` infers the generic arguments from those operators.

<GaGeneration>

One generation of this configuration. Each chip names the setting that controls the step. An optional `Refiner` runs between mutation and evaluation, and `Terminator` can end the run after any generation.

</GaGeneration>

## Use operator recommendations

Some problems and search spaces recommend operators. Use `For(problem, ...)` when those recommendations cover the required parameters you do not supply:

```csharp
var algorithm = GeneticAlgorithm.For(
    travelingSalesmanProblem,
    populationSize: 100,
    maximumGenerations: 500);
```

For each required operator, `For(problem, ...)` checks these sources in order:

1. The operator argument passed to `For(...)`.
2. A recommendation from the problem.
3. A recommendation from the problem's search space.

`For(searchSpace, ...)` uses the same order without the problem step. A source may decline to recommend an operator for its current state. The factory then continues to the next source. If any required operator remains missing, the factory throws `InvalidOperationException` and names all missing parameters.

### Built-in recommendations

| Source                     | Creator                    | Crossover                    | Mutator            |
| -------------------------- | -------------------------- | ---------------------------- | ------------------ |
| `PermutationSearchSpace`   | `RandomPermutationCreator` | `EdgeRecombinationCrossover` | `InversionMutator` |
| `TravelingSalesmanProblem` | none                       | `OrderCrossover`             | none               |

This means the example uses order crossover from `TravelingSalesmanProblem`, then random creation and inversion mutation from `PermutationSearchSpace`. The problem recommendation wins over the search space recommendation for crossover.

Each standard algorithm has a public defaults class, such as `GeneticAlgorithmDefaults` or `NSGA2Defaults`. Direct record construction, `Create(...)` and `For(...)` read the same values for omitted algorithm settings. Switching construction forms therefore does not change an omitted population size, selector or evaluator. Operator recommendations are separate because a problem or search space owns the information needed to make them. [Algorithms and defaults](/reference/algorithms) lists every default.

`For(searchSpace, ...)` returns a configuration that can run against any compatible problem. `GeneticAlgorithm`, `OffspringSelectionGeneticAlgorithm` and `NSGA2` request a creator, crossover and mutator. `EvolutionStrategy` and `HillClimber` request a creator and mutator. Optional operators are not populated from recommendations. For example, `EvolutionStrategy.Crossover` remains `null` unless the caller supplies it.

A problem or search space of your own can recommend operators too. [Write an algorithm](/extend/writing-algorithms#recommend-operators) shows the contract.

Recommendations are documented starting points. They are not tuned for every instance and changing them can change results. State important choices explicitly when a configuration must remain independent of future recommendation changes:

```csharp
var algorithm = GeneticAlgorithm.For(travelingSalesmanProblem)
    with { Crossover = new EdgeRecombinationCrossover() };
```

Use `Create(...)` when every required operator is part of the experiment. Optional arguments override algorithm defaults in either form.

## Run it

Ask for only the final state when intermediate progress is not needed:

```csharp
var finalState = await algorithm.RunToCompletionAsync(problem, random);
```

Stream states for progress, visualization or early inspection:

```csharp
await foreach (var state in algorithm.RunStreaming(problem, random))
{
    Console.WriteLine(state.Population.EvaluatedCandidates.Count);
}
```

Each call starts a fresh run. See [Algorithm runs](/guide/execution/running-algorithms) for cancellation, budgets and reproducibility.

## When to refresh scores {#reevaluation}

A genetic algorithm normally reuses the scores of surviving candidates. If travel times change between generations, yesterday’s fastest route might be slower today. Set a [trigger](/reference/glossary#trigger) to score the parents again before selection.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#reevaluate-parents{csharp}

<Reevaluation>

A population of 20 starts with 20 evaluations. Each of four steps scores 20 new candidates. The upper row shows extra evaluations of the parents. Creating the initial population does not advance the trigger, so every second step means steps 2 and 4.

</Reevaluation>

These extra calls consume the evaluation budget. If the problem exposes an environment version, use `Trigger.OnChange(Clock.FromEpoch(problem))` to refresh only after a change. Check that any cache also invalidates old scores. See [reevaluation by algorithm](/reference/algorithms#reevaluate-retained-candidates) for supported algorithms, trigger sharing and exceptions.

## How a hill climber chooses a neighbor

A hill climber mutates its current candidate to generate neighbors. It evaluates up to `MaxNeighbors` per step in groups of `BatchSize`. If no neighbor improves on the current candidate, the search stops.

- `FirstImprovement` moves to the best candidate in the first batch that contains an improvement.
- `BestImprovement` examines every batch before choosing the best improvement.

Try both rules on eight fixed scores. Each outline groups one batch. The filled cell marks the chosen neighbor and dashed outlines show batches the search skips.

<script setup>
import CmaSamples from "../../.vitepress/theme/figures/CmaSamples.vue";
import Reevaluation from "../../.vitepress/theme/figures/Reevaluation.vue";
import NeighborBatches from "../../.vitepress/theme/figures/NeighborBatches.vue";
</script>

<NeighborBatches>

With one neighbor per batch, the first improvement is 9. With two per batch, the same batch contains 9 and 7, so the search chooses 7. A single batch of eight gives both rules the same move.

</NeighborBatches>

The [defaults](/reference/algorithms#entry-hillclimberdefaults-batchsize) set both limits to 100. That gives the [comparison example](/examples/compare-algorithms#read-the-result) one batch per step. The illustration holds scores fixed to isolate the decision. In a real run, changing batches can also change the [random streams](/guide/execution/randomness#streams-that-algorithms-pass-to-operators).

## CMA-ES for variables that move together {#cma-es}

When a good change in one variable depends on a change in another, try the **covariance matrix adaptation evolution strategy** (CMA-ES). It draws a population from a normal distribution, then uses the best candidates to adjust the center, spread and orientation of the next distribution.

In this example, moving away from the line `y = x + 1` is expensive. Along that line the score improves as the candidates approach (1, 2).

<CmaSamples>

Each dot is one evaluated candidate. The dashed line marks `y = x + 1` and the cross marks the optimum. The first plot keeps both axes fixed from −5 to 5. The second fits the six samples at each generation. Compare generations 25 and 50 to see the population travel along the line.

</CmaSamples>

### Run the example

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/CMAEvolutionStrategyDocumentationSpecs.cs#cma-es-imports{csharp}

In this problem the two variables must change together. A step across that direction costs a million times more than a step along it:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/CMAEvolutionStrategyDocumentationSpecs.cs#cma-es-problem{csharp}

`CMAEvolutionStrategy` runs without any settings:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/CMAEvolutionStrategyDocumentationSpecs.cs#cma-es-run{csharp}

The run converges to the optimum at (1, 2) and ends by itself after fewer than 300 generations of six candidates.

### Choose where it starts

By default, the first generation is sampled around a random vector, with a standard deviation of 30% of the distance between the bounds of each variable. When you already know a good vector, start there with smaller steps:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/CMAEvolutionStrategyDocumentationSpecs.cs#cma-es-start{csharp}

`InitialStepSizes` takes one value for all variables or one for each. The optimum should lie within about three of these steps from the start. A variable without two finite bounds has no default, so it needs a value. The default creator needs finite bounds too, so replace it as shown.

### Choose the population size

The default population is small and converges fast, to the nearest good optimum. If runs with different seeds end in different optima, increase `PopulationSize`, for example by doubling it. A larger population also copes better with noise. Difficult problems need more than the default of 1000 generations from about 20 variables on.

### Know when it ends

The run ends by itself when continuing is pointless. `StopReason` of the last state tells why:

| Reason               | Meaning                                                                                          |
| -------------------- | ------------------------------------------------------------------------------------------------ |
| `Converged`          | The standard deviation of every variable fell below 1e-12 of its initial value                   |
| `EqualBest`          | The best candidates of many generations in a row had equal quality, as on a constant function    |
| `PrecisionExhausted` | A step has become too small to change the mean in double precision                               |
| `IllConditioned`     | The condition number of the covariance matrix exceeded 1e14, or the matrix became unusable       |
| `Diverged`           | The samples spread 10,000 times wider than at the start, so the initial steps were far too small |

The reason is `null` when something else ended the run, such as `MaximumGenerations` or a budget. None of the reasons proves that the optimum is global. The algorithm does not restart.

### Know what the state holds

Every evaluated candidate lies within the bounds, and an optimum on a bound needs no special treatment. The population holds the latest samples only, so use an [analyzer](/guide/execution/observability-and-analysis) to keep the best candidate of the whole run. `Distribution` holds everything the algorithm has learned. Pass the last state as `initialState` to continue the search in another run. Give that run another seed, because the same seed would repeat the random draws of the first run.

## Let the search find its step sizes {#self-adaptation}

A mutation step size that suits the start of a run is too large near the optimum, and variables on different scales need different step sizes. With **self-adaptation** every candidate carries its own step sizes. They are mutated with the candidate and survive when it is selected, so you set only where they start.

::: warning Experimental
Self-adaptation is in the Experimental package, whose API may change between prereleases. Add it with `dotnet add package HEAL.HeuristicLib.Experimental --prerelease`.
:::

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/SelfAdaptationDocumentationSpecs.cs#self-adaptation-imports{csharp}

In this problem the last variable is 1000 times more sensitive than the first. No single step size suits all four:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/SelfAdaptationDocumentationSpecs.cs#self-adaptation-problem{csharp}

### Use the self-adaptive evolution strategy

`EvolutionStrategy.SelfAdaptive` is the textbook algorithm, ready to run:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/SelfAdaptationDocumentationSpecs.cs#self-adaptation-evolution-strategy{csharp}

The run brings all four variables to their optimum at 1. The problem evaluates only the **object parameters**, here the point. The **strategy parameters** hold the step sizes, one per variable. Pass `stepSizePerPosition: false` to share one step size across all variables, which is enough when they have similar scales.

Start with a step size no wider than the bounds. Selection grows one that is too small, which only costs generations. One many times wider than the bounds can leave the run stuck at their corners.

### Add self-adaptation to any algorithm

The evolution strategy has no special support for this. Self-adaptation comes from the operators and from a decoder, so you can add it to other algorithms too. This genetic algorithm evolves its step sizes the same way:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/SelfAdaptationDocumentationSpecs.cs#self-adaptation-genetic-algorithm{csharp}

- The algorithm searches candidates made of two parts, the point and its step sizes. `On` places an operator on one part, and the creator and the crossover combine one for each.
- `LogNormalSelfAdaptiveMutator` mutates the step sizes first, then the point with the new step sizes.
- `Decoded(stepSizes)` turns the algorithm into one for the original problem, which sees only the point.

Any algorithm with a creator and a mutator can be built this way. Whether it finds good step sizes depends on its selection. Good step sizes spread only when many children compete for few places, so this genetic algorithm mutates every child and uses a tournament size of 7. With the default tournament size of 2 it does not solve the problem.

To adapt the step sizes of one part of a [composite candidate](/guide/fundamentals/search-spaces#composite-search-spaces), pass that part to `StepSizeSelfAdaptation.For(component)`, such as `Part2` of the composite search space type. Then place the mutator on the part and its step sizes with `new LogNormalSelfAdaptiveMutator().On(stepSizes.Adapted).KeepOthers()`, which leaves the other parts unchanged. To mutate another part as well, such as an order, pass both slots to `CompositeMutator.Create` and call `KeepOthers()` on the result. The slot of the order is `new SwapMutator().AppliedAtRate(0.5).On(stepSizes.ObjectParameters.Then(orderComponent))`. The rate leaves the order of some children unchanged. If every child gets a new order, the step sizes stop adapting once the order is good. [Candidate model](/reference/candidate-model#strategy-parameters-and-self-adaptation) explains the concepts. To change one mutation strength for the whole run by feedback instead, see [Adaptable parameters](/guide/fundamentals/operator-composition#adaptable-parameters).

## Keep exploring with age layers {#age-layers}

A genetic algorithm can converge on a mediocre solution, because good candidates displace new ones before those can improve. The age-layered population structure (ALPS) splits the population into layers by age. Young candidates compete only with each other, and the bottom layer regularly starts over with random candidates.

::: warning Experimental
`AlpsGeneticAlgorithm` is in the Experimental package, whose API may change between prereleases. Add it with `dotnet add package HEAL.HeuristicLib.Experimental --prerelease`.
:::

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/AlpsDocumentationSpecs.cs#alps-imports{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/AlpsDocumentationSpecs.cs#alps-run{csharp}

A candidate's age counts the generations its genetic material has been in the population. A random candidate starts at zero, and an offspring is one generation older than its older parent. Each layer selects parents from its own members and from the next younger layer. A candidate that gets too old for its layer moves up, where it competes for a place. With the default `AgingScheme.Polynomial` and an age gap of 10, the age limits here are 10, 20, 40 and 90 generations. The last layer has no limit and holds the best candidate of this run.

The layers hold `AgedCandidate<T>` records, which pair the problem's candidate with the generation its genetic material entered the population. The state's `Population` gives the real vectors of all layers without their birth generations, so `best.Candidate` above is a real vector, and population traces and terminators such as `TargetTerminator` work as for a genetic algorithm. Every operator works on real vectors too, except the selector. It sees the aged candidates, so that each parent brings its birth generation along, and a selector of your own is written for them, such as `new TournamentSelector<AgedCandidate<RealVector>>(3)`.

The search state shows the layers from youngest to oldest, and `AgedPopulation` holds the aged candidates of all of them. `GetAge` gives a candidate's age in the state:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/AlpsDocumentationSpecs.cs#alps-layers{csharp}

- `LayerSize` is the size of each layer. With all five layers open, this run evaluates about 250 candidates per generation, so compare it with other algorithms by evaluations.
- `AgeGap` is the number of generations before the bottom layer starts over. It also scales the age limits.
- `NumberOfLayers` caps how many layers can open and defaults to 10. Set it to `null` to let the aging schedule open layers throughout the run. In this example, the fifth layer opens after 90 generations.
- `Elites` keeps the best members of each layer. When the bottom layer starts over, it loses its best members too. Their offspring in the next layer carry on what they found.
- `MatingPoolRange` sets how many younger layers each layer selects parents from, and `AgeInheritance` moves an offspring's age from its older toward its younger parent's.
- Each layer calls its operators at most once per generation, so they see the candidates of one layer at a time. The selector sees the layer's mating pool, which can include younger layers. A reseeded layer only calls the creator, refiner and evaluator. The terminator and interceptor see the whole state once per generation.

## Compare algorithms fairly

- Use the same problem instances and seed schedule.
- Compare outcomes over repeated runs.
- Record evaluation counts when algorithms do different amounts of work per iteration.
- Include a simple baseline.
- Avoid tuning on the same instances used for the final comparison.

The [Experiments](/guide/execution/experiments) API helps express repetitions and parameter grids. [Compare algorithms](/examples/compare-algorithms) applies these rules to a genetic algorithm and a hill climber.

## Custom algorithms

Most domain customization belongs in a problem or operator. Create an algorithm only when the state transition or control flow itself is new. Read [Writing algorithms](/extend/writing-algorithms) before implementing one.

## Next steps

- [Algorithm runs](/guide/execution/running-algorithms) covers streaming, cancellation and budgets.
- [Advanced concepts](/guide/advanced) explains how to change an existing search and measure the effect.
