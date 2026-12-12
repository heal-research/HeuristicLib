# Algorithms and defaults

The algorithms of the core package, the operators each one requires and the value it takes for every setting you omit. [Algorithms](/guide/fundamentals/algorithms) explains how to choose and construct one.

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

The settings it shares with the genetic algorithm have the same defaults.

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

### `CMAEvolutionStrategyDefaults`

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

A `MaximumGenerations` of `null` lets a run end on its terminator alone. Defaults are starting points, not tuned values. Record the values you rely on when a result must stay reproducible.

## Reevaluate retained candidates

GA, offspring selection GA, Evolution Strategy, NSGA-II and Hill Climber accept an optional `reevaluation` trigger. Experimental ALPS, the open-ended relevant alleles preserving GA and the self-adaptive Evolution Strategy support it too. By default they keep the scores of retained candidates. Use `Trigger.EveryIteration()` or `Trigger.EveryNthIteration(10)` to request fresh evaluations before using retained candidates. Creating the initial population does not count. A supplied initial state is trusted and the ordinary trigger check applies before its first step.

For a dynamic problem, use `reevaluation: Trigger.OnChange(Clock.FromEpoch(problem))`. The trigger reads the clock at executor construction and compares successive readings once per generation. An external version clock works the same way. Each consumer tracks its own previous reading in a child scope unless the trigger is explicitly shared.

Each Cycle turn or Pipeline stage normally starts with a fresh trigger. It restarts the interval count and cannot detect changes that occurred before it started. To carry the count or last reading across sequential stages, give them the same trigger instance and call `.Sharing(trigger)` on the enclosing cycle or pipeline. Independent consumers should each track changes separately because checking a shared trigger advances it for everyone.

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
