# Algorithms and defaults

The algorithms of the core package, the operators each one requires and the value it takes for every setting you omit. [Algorithms](/guide/fundamentals/algorithms) explains how to choose and construct one.

<PageLookup label="Find an algorithm or a default" example="Try population size or HillClimber" />

## Search algorithms

| Algorithm                               | Search state                 | Requires                          | Optional operators                                                                                       | Source                             |
| --------------------------------------- | ---------------------------- | --------------------------------- | -------------------------------------------------------------------------------------------------------- | ---------------------------------- |
| `GeneticAlgorithm<T>`                   | `PopulationState<T>`         | `Creator`, `Crossover`, `Mutator` | `Selector`, `Evaluator`, `Refiner`, `Terminator`, `Interceptor`                                          | Holland (1975)                     |
| `OffspringSelectionGeneticAlgorithm<T>` | `OffspringSelectionState<T>` | `Creator`, `Crossover`, `Mutator` | `Selector`, `Evaluator`, `Refiner`, `Terminator`, `Interceptor`                                          | Affenzeller and Wagner (2005)      |
| `AlpsGeneticAlgorithm<T>`               | `AlpsState<T>`               | `Creator`, `Crossover`, `Mutator` | `Selector`, `Evaluator`, `Refiner`, `Terminator`, `Interceptor`                                          | Hornby (2006)                      |
| `IslandGeneticAlgorithm<T>`             | `IslandState<T>`             | `Creator`, `Crossover`, `Mutator` | `Selector`, `EmigrantSelector`, `ImmigrantReplacer`, `Evaluator`, `Refiner`, `Terminator`, `Interceptor` | Tanese (1989)                      |
| `EvolutionStrategy<T>`                  | `PopulationState<T>`         | `Creator`, `Mutator`              | `Crossover`, `Selector`, `Evaluator`, `Refiner`, `MutationStrengthAdaptation`, `Interceptor`             | Rechenberg (1973); Schwefel (1981) |
| `CMAEvolutionStrategy`                  | `CMAEvolutionStrategyState`  | none                              | `Creator`, `Evaluator`, `Interceptor`                                                                    | Hansen and Ostermeier (2001)       |
| `ParticleSwarmOptimization`             | `ParticleSwarmState`         | none                              | `Creator`, `Evaluator`, `Interceptor`                                                                    | Kennedy and Eberhart (1995)        |
| `NSGA2<T>`                              | `PopulationState<T>`         | `Creator`, `Crossover`, `Mutator` | `Selector`, `Evaluator`, `Refiner`, `Interceptor`                                                        | Deb et al. (2002)                  |
| `GSEMO<T>`                              | `PopulationState<T>`         | `Creator`, `Mutator`              | `Evaluator`, `Refiner`, `Interceptor`                                                                    | Giel (2003)                        |
| `HillClimber<T>`                        | `SingleSolutionState<T>`     | `Creator`, `Mutator`              | `Evaluator`, `Refiner`, `Interceptor`                                                                    |                                    |
| `RandomSearch<T>`                       | `SingleSolutionState<T>`     | `Creator`                         | `Evaluator`, `Refiner`, `Interceptor`                                                                    | Brooks (1958)                      |

`For(problem, ...)` and `For(searchSpace, ...)` fill missing required operators from [recommendations](#operator-recommendations). Optional operators are never filled from recommendations. `CMAEvolutionStrategy` and `ParticleSwarmOptimization` optimize real vectors only. They require no operators, so they have neither `Create(...)` nor `For(...)`.

## Defaults

Each algorithm reads its defaults from a public class, such as `GeneticAlgorithmDefaults`. Direct construction, `Create(...)` and `For(...)` use the same values.

### `GeneticAlgorithmDefaults`

| Setting              | Default                        |
| -------------------- | ------------------------------ |
| `PopulationSize`     | 100                            |
| `MaximumGenerations` | 1000                           |
| `MutationRate`       | 0.1                            |
| `Elites`             | 1                              |
| `NumberOfOffspring`  | One for every remaining place  |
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

### `AlpsGeneticAlgorithmDefaults`

For the generation limit, mutation rate, elites and evaluator, see the [shared genetic algorithm defaults](#geneticalgorithmdefaults). Elites apply to each layer.

| Setting           | Default                                   |
| ----------------- | ----------------------------------------- |
| `LayerSize`       | 100                                       |
| `NumberOfLayers`  | 10                                        |
| `AgeGap`          | 20                                        |
| `AgingScheme`     | `AgingScheme.Polynomial`                  |
| `MatingPoolRange` | 1                                         |
| `AgeInheritance`  | 1                                         |
| `Selector`        | `GeneralizedRankSelector` with pressure 4 |

[Age layers](/examples/age-layers) explains these settings.

### `IslandGeneticAlgorithmDefaults`

For the generation limit, mutation rate, elites, selector and evaluator, see the [shared genetic algorithm defaults](#geneticalgorithmdefaults). Elites apply to each island.

| Setting             | Default                       |
| ------------------- | ----------------------------- |
| `NumberOfIslands`   | 5                             |
| `IslandSize`        | 100                           |
| `MigrationInterval` | 20                            |
| `Migrants`          | 0.15, a share of `IslandSize` |
| `Topology`          | `MigrationTopology.Ring`      |
| `EmigrantSelector`  | `BestSelector`                |
| `ImmigrantReplacer` | `PlusSelectionReplacer`       |

[Islands](/examples/islands) explains these settings.

### `EvolutionStrategyDefaults`

| Setting              | Default            |
| -------------------- | ------------------ |
| `PopulationSize`     | 15                 |
| `NumberOfOffspring`  | 100                |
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

The learning rates and recombination weights are not settings. They follow from the number of variables and the population size, as in Hansen (2016, Table 1).

### `ParticleSwarmOptimizationDefaults`

| Setting              | Default                                                    |
| -------------------- | ---------------------------------------------------------- |
| `SwarmSize`          | 40                                                         |
| `Inertia`            | 1 / (2 ln 2) ≈ 0.72                                        |
| `PersonalAttraction` | 1/2 + ln 2 ≈ 1.19                                          |
| `SocialAttraction`   | 1/2 + ln 2 ≈ 1.19                                          |
| `Topology`           | `RandomSwarmTopology`, each particle informs 3 random ones |
| `VelocityUpdate`     | `Spherical`                                                |
| `BoundHandling`      | `TurnBack`                                                 |
| `MaximumIterations`  | 1000                                                       |
| `Creator`            | `UniformDistributedCreator`                                |
| `Evaluator`          | `ProblemEvaluator`                                         |

All values except the iteration limit follow standard particle swarm optimization 2011 (Clerc, 2012). [Particle swarm](/guide/algorithms/particle-swarm) explains these settings.

### `NSGA2Defaults`

| Setting                | Default                                                        |
| ---------------------- | -------------------------------------------------------------- |
| `PopulationSize`       | 100                                                            |
| `MaximumGenerations`   | 1000                                                           |
| `MutationRate`         | 0.1                                                            |
| `Selector`             | `ParetoCrowdingTournamentSelector`, dominating on equal values |
| `DominateOnEqualities` | `true`                                                         |
| `Evaluator`            | `ProblemEvaluator`                                             |

`DominateOnEqualities` decides whether a candidate can push out another one with the same objective vector. [NSGA-II](/guide/algorithms/nsga-ii#decide-about-equal-designs) explains how it relates to the option of the selector.

### `GSEMODefaults`

| Setting             | Default            |
| ------------------- | ------------------ |
| `MaximumIterations` | 100,000            |
| `BatchSize`         | 1                  |
| `Evaluator`         | `ProblemEvaluator` |

With a batch size of 1, each iteration creates one candidate, so the limit allows as many candidates as the defaults of `NSGA2`. The archive has [no size limit](/guide/algorithms/g-semo#watch-the-size-of-the-archive).

### `HillClimberDefaults`

| Setting        | Default            |
| -------------- | ------------------ |
| `Direction`    | `FirstImprovement` |
| `MaxNeighbors` | 100                |
| `BatchSize`    | 100                |
| `Evaluator`    | `ProblemEvaluator` |

With `BatchSize` equal to `MaxNeighbors`, both directions inspect the full neighborhood of 100 sampled candidates. [Compare the two directions with smaller batches](/guide/fundamentals/algorithms#how-a-hill-climber-chooses-a-neighbor).

### `RandomSearchDefaults`

| Setting             | Default            |
| ------------------- | ------------------ |
| `MaximumCandidates` | 100,000            |
| `BatchSize`         | 100                |
| `Evaluator`         | `ProblemEvaluator` |

Every batch yields one state with the best candidate so far. The last batch is cut so that a run creates exactly `MaximumCandidates` candidates. Set it to `null` to remove the limit.

For algorithms with `MaximumGenerations` or `MaximumIterations`, setting it to `null` removes the limit. Supply a terminator or external budget if needed. Record the settings you rely on when a result must stay reproducible.

## Reevaluation of retained candidates {#reevaluate-retained-candidates}

[Compare evaluation costs](/guide/fundamentals/algorithms#reevaluation) for the same genetic algorithm under three different schedules.

The genetic algorithm, offspring selection genetic algorithm, ALPS, island genetic algorithm, evolution strategy, particle swarm, NSGA-II, G-SEMO and hill climber accept an optional `Reevaluation` trigger. The Experimental open-ended relevant alleles preserving GA and the self-adaptive evolution strategy also support it.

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

`RandomSearch` has no `Reevaluation` setting, because the candidate it keeps does not influence which candidates it creates next.

ALPS checks the trigger once per generation and calls the evaluator separately for each nonempty layer before forming any mating pools. Reevaluation preserves birth generations and layer membership and skips refinement. With batch-based environmental updates, layers can therefore see different environments.

The island genetic algorithm also checks the trigger once per generation and calls the evaluator once for each island. A candidate that several islands hold is scored once on each. An island produces its offspring before the next island is scored again, so islands can see different environments too.

`ParticleSwarmOptimization` scores the best position of every particle again before the particles move. The new scores decide which positions attract the swarm and which positions the particles go on remembering.

`GSEMO` scores the whole archive again before it chooses the parents. It then removes the members that the new scores make dominated or equal to another one. The cost grows with the size of the archive.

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
| `DecodingAlgorithm`                | `algorithm.Decoded(decoder)`                                    | Searches genotypes that a decoder maps to the problem's candidates    |
| `OperatorCountBudgetAlgorithm`     | `LimitedToInvocations`, `LimitedToCandidates`, `LimitedToCount` | Stops when counted operator work reaches a limit                      |
| `OperatorDurationBudgetAlgorithm`  | `algorithm.LimitedToDuration(limit, placement)`                 | Stops when timed operator work reaches a limit                        |
| `AlgorithmDurationBudgetAlgorithm` | `algorithm.LimitedToDuration(limit)`                            | Stops when the algorithm's own running time reaches a limit           |
| `NamedAlgorithm`                   | `algorithm.Named(name)`                                         | Gives an algorithm a name that selections can find                    |
| `SharingAlgorithm`                 | `algorithm.Sharing(configurations)`                             | Keeps one executor for the listed configurations across child scopes  |

## References

- Affenzeller, M. and Wagner, S. (2005). [Offspring selection: A new self-adaptive selection scheme for genetic algorithms](https://doi.org/10.1007/3-211-27389-1_52). Adaptive and Natural Computing Algorithms, 218–221.
- Brooks, S. H. (1958). [A discussion of random methods for seeking maxima](https://doi.org/10.1287/opre.6.2.244). Operations Research 6(2), 244–251.
- Clerc, M. (2012). [Standard particle swarm optimisation](https://hal.science/hal-00764996). HAL hal-00764996.
- Deb, K., Pratap, A., Agarwal, S. and Meyarivan, T. (2002). [A fast and elitist multiobjective genetic algorithm: NSGA-II](https://doi.org/10.1109/4235.996017). IEEE Transactions on Evolutionary Computation 6(2), 182–197.
- Giel, O. (2003). [Expected runtimes of a simple multi-objective evolutionary algorithm](https://doi.org/10.1109/CEC.2003.1299908). The 2003 Congress on Evolutionary Computation 3, 1918–1925.
- Hansen, N. (2016). [The CMA evolution strategy: A tutorial](https://arxiv.org/abs/1604.00772). arXiv:1604.00772.
- Hansen, N. and Ostermeier, A. (2001). [Completely derandomized self-adaptation in evolution strategies](https://doi.org/10.1162/106365601750190398). Evolutionary Computation 9(2), 159–195.
- Holland, J. H. (1975). Adaptation in natural and artificial systems: An introductory analysis with applications to biology, control, and artificial intelligence. University of Michigan Press.
- Hornby, G. S. (2006). [ALPS: The age-layered population structure for reducing the problem of premature convergence](https://doi.org/10.1145/1143997.1144142). Proceedings of the 8th Annual Conference on Genetic and Evolutionary Computation, 815–822.
- Kennedy, J. and Eberhart, R. (1995). [Particle swarm optimization](https://doi.org/10.1109/ICNN.1995.488968). Proceedings of ICNN'95 – International Conference on Neural Networks 4, 1942–1948.
- Rechenberg, I. (1973). Evolutionsstrategie: Optimierung technischer Systeme nach Prinzipien der biologischen Evolution. Frommann-Holzboog.
- Schwefel, H.-P. (1981). Numerical optimization of computer models. Wiley.
- Tanese, R. (1989). Distributed genetic algorithms. Proceedings of the Third International Conference on Genetic Algorithms, 434–439.
