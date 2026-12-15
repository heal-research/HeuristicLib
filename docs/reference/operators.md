# Operators by encoding

The operators of the core package, grouped by the candidate they work on. [Operators](/guide/fundamentals/operators) explains the roles, and [Operator composition](/guide/fundamentals/operator-composition) covers the operators that combine others.

Operators with a `Positions` setting change a subset of positions. An integer is an exact count of positions, a fraction is a per-position probability, and `1.0` means all positions. [Operators](/guide/fundamentals/operators#choose-the-positions-an-operator-changes) explains the setting.

## Real vectors

Candidate `RealVector`, search space `BoundedRealVectorSearchSpace`.

| Operator                               | Role      | Does                                                                                             |
| -------------------------------------- | --------- | ------------------------------------------------------------------------------------------------ |
| `UniformDistributedCreator`            | Creator   | Draws each element uniformly within the bounds                                                   |
| `NormalDistributedCreator`             | Creator   | Draws each element from a normal distribution, clamped to the bounds                             |
| `UniformArithmeticCrossover`           | Crossover | Computes a fixed weighted average of the parents at selected `Positions`                         |
| `BlendAlphaCrossover`                  | Crossover | Samples each element from the parents' interval widened by `Alpha`                               |
| `BlendAlphaBetaCrossover`              | Crossover | Widens the interval beyond the better parent by `Alpha` and the worse by `Beta`                  |
| `DiscreteCrossover`                    | Crossover | Takes each element from a randomly chosen parent                                                 |
| `HeuristicCrossover`                   | Crossover | Extrapolates from the worse parent toward the better one                                         |
| `LocalCrossover`                       | Crossover | Draws a separate convex weight for each element                                                  |
| `RandomConvexCrossover`                | Crossover | Draws one convex weight shared by all elements                                                   |
| `SimulatedBinaryCrossover`             | Crossover | Simulated binary crossover (SBX)                                                                 |
| `SelfAdaptiveSimulatedBinaryCrossover` | Crossover | The self-adaptive variant of SBX                                                                 |
| `SinglePointCrossover`                 | Crossover | Joins the head of one parent with the tail of the other                                          |
| `GaussianMutator`                      | Mutator   | Adds normal noise with standard deviation `MutationStrength` to selected `Positions`             |
| `PolynomialMutator`                    | Mutator   | Bounded polynomial mutation of selected `Positions`, clamped to the bounds                       |
| `NonUniformMutator`                    | Mutator   | Moves selected `Positions` toward a bound with decreasing strength over time                     |
| `BoundsClampingMutator`                | Mutator   | Clamps every element to the search-space bounds                                                  |
| `UniformMutator`                       | Mutator   | Resamples selected `Positions` uniformly within the bounds                                       |
| `BreederGeneticAlgorithmMutator`       | Mutator   | Moves selected `Positions` by random fractions of `SearchIntervalFactor` times the bounds' width |

## Integer vectors

Candidate `IntegerVector`, search space `IntegerVectorSearchSpace`. The rounded operators compute a real value and round it into the bounds.

| Operator                            | Role      | Does                                                             |
| ----------------------------------- | --------- | ---------------------------------------------------------------- |
| `UniformDistributedCreator`         | Creator   | Draws each element uniformly within the bounds                   |
| `NormalDistributedCreator`          | Creator   | Draws each element from a rounded normal distribution            |
| `DiscreteCrossover`                 | Crossover | Takes each element from a randomly chosen parent                 |
| `SinglePointCrossover`              | Crossover | Joins the head of one parent with the tail of the other          |
| `RoundedBlendAlphaCrossover`        | Crossover | Samples each element from the parents' range, widened by `Alpha` |
| `RoundedBlendAlphaBetaCrossover`    | Crossover | Like blend alpha, widened by `Alpha` and `Beta`                  |
| `RoundedHeuristicCrossover`         | Crossover | Steps from the worse parent past the better one                  |
| `RoundedLocalCrossover`             | Crossover | A random weighted average per element                            |
| `RoundedUniformArithmeticCrossover` | Crossover | A weighted average at selected `Positions`                       |
| `UniformMutator`                    | Mutator   | Replaces selected `Positions` with uniform values                |
| `RoundedNormalMutator`              | Mutator   | Adds rounded normal noise to selected `Positions`                |

## Bool vectors

Candidate `BoolVector`, search space `BoolVectorSearchSpace` or `FixedCardinalityBoolVectorSearchSpace`.

| Operator                  | Role      | Does                                                                      |
| ------------------------- | --------- | ------------------------------------------------------------------------- |
| `RandomBoolVectorCreator` | Creator   | Sets each element with probability `SetProbability`                       |
| `BitUniformCrossover`     | Crossover | Takes each element from a randomly chosen parent                          |
| `NPointCrossover`         | Crossover | Alternates between parents at distinct cut positions                      |
| `BitFlipMutator`          | Mutator   | Flips the bits at selected `Positions`                                    |
| `BitSwapMutator`          | Mutator   | Swaps one set and one cleared element, so the count of set elements stays |

## Permutations

Candidate `Permutation`, search space `PermutationSearchSpace`.

| Operator                        | Role      | Does                                                                          |
| ------------------------------- | --------- | ----------------------------------------------------------------------------- |
| `PredefinedPermutationCreator`  | Creator   | Cycles through or samples from supplied permutations                          |
| `RandomPermutationCreator`      | Creator   | Draws a uniformly random permutation                                          |
| `OrderCrossover`                | Crossover | Keeps a segment of one parent, fills the rest in the other's order            |
| `EdgeRecombinationCrossover`    | Crossover | Builds a child using neighbor relationships from both parents                 |
| `CosaCrossover`                 | Crossover | Reverses a circular segment to insert a successor edge from the second parent |
| `CyclicCrossover`               | Crossover | Alternates the parent contributing each cycle                                 |
| `CyclicCrossover2`              | Crossover | Takes one sampled cycle from the first parent and the rest from the second    |
| `MaximalPreservativeCrossover`  | Crossover | Extends a retained circular segment with unused parental successors           |
| `OrderBasedCrossover`           | Crossover | Transfers the relative order of selected values                               |
| `OrderCrossover2`               | Crossover | Keeps a segment and fills gaps in the second parent's linear order            |
| `PartiallyMatchedCrossover`     | Crossover | Copies a segment through swaps that preserve uniqueness                       |
| `PositionBasedCrossover`        | Crossover | Keeps sampled positions and fills gaps in the other parent's order            |
| `UniformLikeCrossover`          | Crossover | Chooses available parental values by position and fills gaps randomly         |
| `SwapMutator`                   | Mutator   | Swaps the elements at two distinct positions                                  |
| `InversionMutator`              | Mutator   | Reverses a segment                                                            |
| `InsertionMutator`              | Mutator   | Moves one element to a sampled position                                       |
| `ScrambleMutator`               | Mutator   | Shuffles an inclusive random segment                                          |
| `Swap3Mutator`                  | Mutator   | Rotates values at three distinct positions                                    |
| `TranslocationMutator`          | Mutator   | Moves an inclusive segment within the remaining sequence                      |
| `TranslocationInversionMutator` | Mutator   | Reverses an inclusive segment and moves it within the remaining sequence      |

## Expression trees

Candidate `ExpressionTree`, search space `ExpressionTreeSearchSpace`. [Symbolic expressions](/guide/domains/symbolic-expressions) and [Symbolic regression](/guide/domains/symbolic-regression) explain the settings and the numeric perturbations.

| Operator                         | Role      | Does                                                         |
| -------------------------------- | --------- | ------------------------------------------------------------ |
| `GrowTreeCreator`                | Creator   | Grows trees of mixed shape up to `MaximumDepth`              |
| `FullTreeCreator`                | Creator   | Builds trees whose leaves all sit at `Depth`                 |
| `RampedHalfAndHalfTreeCreator`   | Creator   | Mixes grow and full trees over a range of depths             |
| `BalancedTreeCreator`            | Creator   | Builds trees of a requested length breadth-first             |
| `ProbabilisticTreeCreator`       | Creator   | Probabilistic tree creation (PTC2) for a requested length    |
| `SubtreeCrossover`               | Crossover | Replaces a subtree of one parent with a subtree of the other |
| `SubtreeMutator`                 | Mutator   | Replaces a random subtree with a newly grown one             |
| `ShrinkSubtreeMutator`           | Mutator   | Replaces an operation with a terminal                        |
| `NodeReplacementMutator`         | Mutator   | Replaces one symbol with another of the same arity           |
| `LocalPerturbationMutator`       | Mutator   | Perturbs constants and variable weights                      |
| `NumericParameterFittingRefiner` | Refiner   | Fits the numeric parameters of a symbolic regression model   |

## Any candidate

These operators work for every candidate type.

### Selectors

| Operator                           | Does                                                                                 |
| ---------------------------------- | ------------------------------------------------------------------------------------ |
| `TournamentSelector`               | Picks the best of `TournamentSize` random candidates                                 |
| `ProportionalSelector`             | Picks in proportion to quality                                                       |
| `LinearRankSelector`               | Picks in proportion to rank                                                          |
| `GeneralizedRankSelector`          | Picks by rank with a configurable `Pressure`                                         |
| `RandomSelector`                   | Picks uniformly                                                                      |
| `BestSelector`                     | Picks the best candidates                                                            |
| `WorstSelector`                    | Picks the worst candidates                                                           |
| `ParetoCrowdingTournamentSelector` | Tournament by Pareto rank, then crowding distance                                    |
| `EliteSelector`                    | Takes the best `Elites`, then asks another selector for the rest                     |
| `DistinctParentPairsSelector`      | Asks another selector again when both parents of a pair have equal objective vectors |
| `OrderedParentPairsSelector`       | Puts the better candidate of each parent pair first                                  |
| `GenderSpecificSelector`           | Pairs one candidate from each of two selectors                                       |

### Replacers

| Operator                 | Does                                                    |
| ------------------------ | ------------------------------------------------------- |
| `ElitismReplacer`        | Keeps the best `Elites` of the previous population      |
| `PlusSelectionReplacer`  | Keeps the best of parents and offspring together        |
| `CommaSelectionReplacer` | Keeps the best offspring only                           |
| `ParetoCrowdingReplacer` | Keeps candidates by Pareto rank, then crowding distance |

### Evaluators and refiners

| Operator                     | Role      | Does                                                               |
| ---------------------------- | --------- | ------------------------------------------------------------------ |
| `ProblemEvaluator`           | Evaluator | Evaluates through the problem                                      |
| `CachingEvaluator`           | Evaluator | Reuses results for equal keys                                      |
| `LimitEvaluator`             | Evaluator | Returns a fallback objective after `MaxEvaluations`                |
| `RepeatingEvaluator`         | Evaluator | Evaluates repeatedly and aggregates the results                    |
| `RelativeQualityEvaluator`   | Evaluator | Normalizes against a best-known objective vector                   |
| `RefinementEvaluator`        | Evaluator | Evaluates refined copies and discards them                         |
| `NoChangeRefiner`            | Refiner   | Returns the candidates unchanged                                   |
| `IteratedRefiner`            | Refiner   | Applies a refiner to its own output                                |
| `ImprovementCheckingRefiner` | Refiner   | Keeps a refinement only if a criterion counts it as an improvement |
| `PipelineRefiner`            | Refiner   | Applies refiners in order                                          |

### Terminators

| Operator                          | Stops when                                            |
| --------------------------------- | ----------------------------------------------------- |
| `AfterIterationsTerminator`       | A number of iterations is reached                     |
| `AfterElapsedTimeTerminator`      | A time span has passed                                |
| `AfterOperatorCountTerminator`    | A counter reaches a count                             |
| `AfterOperatorDurationTerminator` | A duration reaches a time span                        |
| `TargetTerminator`                | The best objective reaches a target                   |
| `StagnationTerminator`            | The objective has not improved for a number of states |
| `CancellationTokenTerminator`     | A token is canceled                                   |
| `AnyTerminator`                   | Any child terminator fires                            |
| `AllTerminator`                   | All child terminators fire                            |
| `NeverTerminator`                 | Never                                                 |

### Interceptors, mutators, crossovers and creators

| Operator                      | Role        | Does                                                                            |
| ----------------------------- | ----------- | ------------------------------------------------------------------------------- |
| `IdentityInterceptor`         | Interceptor | Returns the state unchanged                                                     |
| `RemoveDuplicatesInterceptor` | Interceptor | Removes duplicate candidates from the state                                     |
| `PipelineInterceptor`         | Interceptor | Applies interceptors in order                                                   |
| `NoChangeMutator`             | Mutator     | Returns the candidates unchanged                                                |
| `PipelineMutator`             | Mutator     | Applies mutators in order                                                       |
| `RandomCrossover`             | Crossover   | Returns one parent unchanged, the first with probability `Bias`, 0.5 by default |
| `SelectFirstParentCrossover`  | Crossover   | Returns the first parent                                                        |
| `SelectSecondParentCrossover` | Crossover   | Returns the second parent                                                       |
| `TransformedCrossover`        | Crossover   | Crosses, then always applies a mutator                                          |
| `TransformedCreator`          | Creator     | Creates, then always applies a mutator                                          |
| `PredefinedCandidatesCreator` | Creator     | Returns given candidates first, then asks another creator                       |
