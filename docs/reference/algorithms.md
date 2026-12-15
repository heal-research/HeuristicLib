# Algorithms and defaults

The algorithms of the core package, the operators each one requires and the value it takes for every setting you omit. [Algorithms](/guide/fundamentals/algorithms) explains how to choose and construct one.

<PageLookup label="Find an algorithm or a default" example="Try population size or HillClimber" />

## Search algorithms

| Algorithm                               | Search state                 | Requires                          | Optional operators                                                                           |
| --------------------------------------- | ---------------------------- | --------------------------------- | -------------------------------------------------------------------------------------------- |
| `GeneticAlgorithm<T>`                   | `PopulationState<T>`         | `Creator`, `Crossover`, `Mutator` | `Selector`, `Evaluator`, `Refiner`, `Terminator`, `Interceptor`                              |
| `OffspringSelectionGeneticAlgorithm<T>` | `OffspringSelectionState<T>` | `Creator`, `Crossover`, `Mutator` | `Selector`, `Evaluator`, `Refiner`, `Terminator`, `Interceptor`                              |
| `EvolutionStrategy<T>`                  | `PopulationState<T>`         | `Creator`, `Mutator`              | `Crossover`, `Selector`, `Evaluator`, `Refiner`, `MutationStrengthAdaptation`, `Interceptor` |
| `CMAEvolutionStrategy`                  | `CMAEvolutionStrategyState`  | none                              | `Creator`, `Evaluator`, `Interceptor`                                                        |
| `NSGA2<T>`                              | `PopulationState<T>`         | `Creator`, `Crossover`, `Mutator` | `Selector`, `Replacer`, `Evaluator`, `Refiner`, `Interceptor`                                |
| `HillClimber<T>`                        | `SingleSolutionState<T>`     | `Creator`, `Mutator`              | `Evaluator`, `Refiner`, `Interceptor`                                                        |

`For(problem, ...)` and `For(searchSpace, ...)` fill missing required operators from [recommendations](#operator-recommendations). Optional operators are never filled from recommendations. `CMAEvolutionStrategy` optimizes real vectors only. It requires no operators, so it has neither `Create(...)` nor `For(...)`.

## Defaults

Each algorithm reads its defaults from a public class, such as `GeneticAlgorithmDefaults`. Direct construction, `Create(...)` and `For(...)` use the same values.

### `GeneticAlgorithmDefaults`

| Setting              | Default                        |
| -------------------- | ------------------------------ |
| `PopulationSize`     | 100                            |
| `MaximumGenerations` | 1000                           |
| `MutationRate`       | 0.1                            |
| `Elites`             | 1                              |
| `Selector`           | `TournamentSelector` of size 2 |
| `Evaluator`          | `ProblemEvaluator`             |

### `OffspringSelectionGeneticAlgorithmDefaults`

For population size, generation limit, mutation rate, elites, selector and evaluator, see the [shared genetic algorithm defaults](#geneticalgorithmdefaults). The following settings control offspring selection.

| Setting                    | Default    |
| -------------------------- | ---------- |
| `SuccessRatio`             | 1          |
| `ComparisonFactor`         | Fixed at 1 |
| `MaximumSelectionPressure` | 100        |
| `OffspringBatchSize`       | 100        |
| `CompareBeforeMutation`    | `false`    |

[Offspring selection](/examples/offspring-selection) explains these settings.

### `EvolutionStrategyDefaults`

| Setting              | Default            |
| -------------------- | ------------------ |
| `PopulationSize`     | 15                 |
| `NumberOfChildren`   | 100                |
| `Strategy`           | `Plus`             |
| `MaximumGenerations` | 1000               |
| `Selector`           | `RandomSelector`   |
| `Evaluator`          | `ProblemEvaluator` |

### CMA-ES · `CMAEvolutionStrategyDefaults` {#cmaevolutionstrategydefaults}

[Follow six candidates through a CMA-ES run](/guide/fundamentals/algorithms#cma-es) to see how the search adapts to a narrow valley.

| Setting              | Default                                                   |
| -------------------- | --------------------------------------------------------- |
| `PopulationSize`     | 4 + ⌊3 ln n⌋ for n variables, such as 10 for 10 variables |
| `InitialStepSizes`   | 30% of the distance between the bounds of each variable   |
| `MaximumGenerations` | 1000                                                      |
| `Creator`            | `UniformDistributedCreator`                               |
| `Evaluator`          | `ProblemEvaluator`                                        |

The learning rates and recombination weights are not settings. They follow from the number of variables and the population size, as in Hansen (2016), [The CMA Evolution Strategy: A Tutorial](https://arxiv.org/abs/1604.00772), Table 1.

### `NSGA2Defaults`

| Setting              | Default                                                        |
| -------------------- | -------------------------------------------------------------- |
| `PopulationSize`     | 100                                                            |
| `MaximumGenerations` | 1000                                                           |
| `MutationRate`       | 0.1                                                            |
| `Selector`           | `ParetoCrowdingTournamentSelector`, dominating on equal values |
| `Replacer`           | `ParetoCrowdingReplacer`, dominating on equal values           |
| `Evaluator`          | `ProblemEvaluator`                                             |

### `HillClimberDefaults`

| Setting        | Default            |
| -------------- | ------------------ |
| `Direction`    | `FirstImprovement` |
| `MaxNeighbors` | 100                |
| `BatchSize`    | 100                |
| `Evaluator`    | `ProblemEvaluator` |

With `BatchSize` equal to `MaxNeighbors`, both directions inspect the full neighborhood of 100 sampled candidates. [Compare the two directions with smaller batches](/guide/fundamentals/algorithms#how-a-hill-climber-chooses-a-neighbor).

For algorithms with `MaximumGenerations`, setting it to `null` removes the generation limit. Supply a terminator or external budget if needed. Record the settings you rely on when a result must stay reproducible.

## Reevaluation of retained candidates {#reevaluate-retained-candidates}

[Compare evaluation costs](/guide/fundamentals/algorithms#reevaluation) for the same genetic algorithm under three different schedules.

The genetic algorithm, offspring selection genetic algorithm, evolution strategy, NSGA-II and hill climber accept an optional `Reevaluation` trigger. Experimental ALPS, the open-ended relevant alleles preserving GA and the self-adaptive evolution strategy also support it.

| Setting                                      | When retained candidates are scored again                                                      |
| -------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| `null` (default)                             | Never. Keep their existing scores.                                                             |
| `Trigger.EveryIteration()`                   | Before each step that uses retained candidates                                                 |
| `Trigger.EveryNthIteration(10)`              | On checks 10, 20, 30 and so on                                                                 |
| `Trigger.OnChange(Clock.FromEpoch(problem))` | When the environment version changes (`IDynamicProblem` from `HEAL.HeuristicLib.Experimental`) |

Creating the initial population does not count as a check. A supplied initial state is trusted and the ordinary trigger check applies before its first step.

### Trigger scope

A change trigger reads its clock at executor construction and compares successive readings once per generation. An external version clock works the same way. Each consumer tracks its own previous reading in a child scope unless the trigger is explicitly shared.

Each Cycle turn or Pipeline stage normally starts with a fresh trigger. It restarts the interval count and cannot detect changes that occurred before it started. To carry the count or last reading across sequential stages, give them the same trigger instance and call `.Sharing(trigger)` on the enclosing cycle or pipeline. Independent consumers should each track changes separately because checking a shared trigger advances it for everyone.

### Evaluation cost and algorithm behavior

When the trigger fires, the configured evaluator scores retained candidates before selection. Selection, adaptation and replacement use the refreshed scores. Offspring selection reuses them across all batches. Earlier published states keep their original scores.

Reevaluation counts toward evaluation budgets and can advance an evaluation-based epoch schedule sooner. If evaluating parents and offspring together exhausts an epoch, the trigger can fire again at the next generation.

With comma selection, random parent selection and no mutation strength adaptation, Evolution Strategy makes no decisions using parent scores. Reevaluation still costs evaluations in this configuration. Plus selection uses refreshed scores when parents compete with their offspring.

Hill Climber reevaluates the incumbent before examining neighbors. If no neighbor improves on the refreshed score, the run publishes the reevaluated incumbent once and stops, even when its score stayed the same. Without reevaluation, a step with no improvement produces no new state.

ALPS checks the trigger once per generation and calls the evaluator separately for each nonempty layer before forming any mating pools. Reevaluation preserves birth generations and layer membership and skips refinement. With batch-based environmental updates, layers can therefore see different environments.

`CMAEvolutionStrategy` has no `Reevaluation` setting, because it retains no candidates. Every generation samples new ones and learns only from their fresh scores. The best score of the previous generation is used only to count generations with equal quality. When the objective changes during a run, the distribution widens again and follows the new optimum. Once the run has ended by itself, for example as `Converged`, it no longer notices a change. Start a new run in that case, because continuing from the last state would end at once.

A cache can return an old score. Choose a cache that invalidates entries when the environment changes, such as `CachedPerEpoch()`. Reevaluation does not freeze the environment or retry when it changes mid-step. For changes between generations, pair `UpdatePolicy.AfterEachIteration` with `ApplyingIterationUpdates()`.

## Operator recommendations

| Source                     | Creator                    | Crossover                    | Mutator            |
| -------------------------- | -------------------------- | ---------------------------- | ------------------ |
| `PermutationSearchSpace`   | `RandomPermutationCreator` | `EdgeRecombinationCrossover` | `InversionMutator` |
| `TravelingSalesmanProblem` | none                       | `OrderCrossover`             | none               |

A problem's recommendation wins over its search space's.

## Algorithms that wrap or combine algorithms

| Algorithm                          | Created with                                                    | Does                                                                  |
| ---------------------------------- | --------------------------------------------------------------- | --------------------------------------------------------------------- |
| `PipelineAlgorithm`                | `first.Then(second)`                                            | Runs each stage to completion and starts the next from its last state |
| `CycleAlgorithm`                   | `first.CycleWith(second)`                                       | Repeats its stages in order, each turn continuing from the last state |
| `StateTerminatedAlgorithm`         | `algorithm.TerminatedBy(terminator)`                            | Stops the inner algorithm when a terminator fires                     |
| `OperatorCountBudgetAlgorithm`     | `LimitedToInvocations`, `LimitedToCandidates`, `LimitedToCount` | Stops when counted operator work reaches a limit                      |
| `OperatorDurationBudgetAlgorithm`  | `algorithm.LimitedToDuration(limit, placement)`                 | Stops when timed operator work reaches a limit                        |
| `AlgorithmDurationBudgetAlgorithm` | `algorithm.LimitedToDuration(limit)`                            | Stops when the algorithm's own running time reaches a limit           |
| `NamedAlgorithm`                   | `algorithm.Named(name)`                                         | Gives an algorithm a name that selections can find                    |
| `SharingAlgorithm`                 | `algorithm.Sharing(configurations)`                             | Keeps one executor for the listed configurations across child scopes  |
