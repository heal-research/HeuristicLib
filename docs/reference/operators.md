# Operators by representation

The operators of the core package, grouped by the candidate they work on. [Operators](/guide/fundamentals/operators) explains the roles, and [Operator composition](/guide/fundamentals/operator-composition) covers the operators that combine others.

An operator for one representation is in the namespace of that representation, such as `HEAL.HeuristicLib.Permutations`. Operators for expression trees are in `HEAL.HeuristicLib.SymbolicRegression`. The operators for [any candidate](#any-candidate) are in `HEAL.HeuristicLib`, except these:

- Selectors and replacers of evolutionary search are in `HEAL.HeuristicLib.Evolutionary`.
- Operators that combine or wrap other operators are in `HEAL.HeuristicLib.Composition`, apart from the [terminators](#terminators) and the operators that count or time calls.
- `DecodingEvaluator` is in `HEAL.HeuristicLib.Decoding`.
- `LocalSearchRefiner` is in `HEAL.HeuristicLib.LocalSearch`.

Operators with a `Positions` setting change a subset of positions. An integer is an exact count of positions, a fraction is a per-position probability, and `1.0` means all positions. [Operators](/guide/fundamentals/operators#choose-the-positions-an-operator-changes) explains the setting.

<PageLookup label="Find an operator by name, role or representation" example="Try permutation mutator" />

## Real vectors

Candidate `RealVector`, search space `BoundedRealVectorSearchSpace`.

| Operator                          | Role      | Does                                                                                             | Source                                   |
| --------------------------------- | --------- | ------------------------------------------------------------------------------------------------ | ---------------------------------------- |
| `UniformDistributedCreator`       | Creator   | Draws each element uniformly within the bounds                                                   |                                          |
| `NormalDistributedCreator`        | Creator   | Draws each element from a normal distribution, clamped to the bounds                             |                                          |
| `UniformArithmeticCrossover`      | Crossover | Computes a fixed weighted average of the parents at selected `Positions`                         | Michalewicz (1992)                       |
| `BlendAlphaCrossover`             | Crossover | Samples each element from the parents' interval widened by `Alpha`                               | Eshelman and Schaffer (1993)             |
| `BlendAlphaBetaCrossover`         | Crossover | Widens the interval beyond the better parent by `Alpha` and the worse by `Beta`                  | Herrera et al. (2003)                    |
| `DiscreteCrossover`               | Crossover | Takes each element from a randomly chosen parent                                                 | Beyer and Schwefel (2002)                |
| `HeuristicCrossover`              | Crossover | Extrapolates from the worse parent toward the better one                                         | Wright (1991)                            |
| `LocalCrossover`                  | Crossover | Draws a separate convex weight for each element                                                  | Dumitrescu et al. (2000)                 |
| `RandomConvexCrossover`           | Crossover | Draws one convex weight shared by all elements                                                   | Dumitrescu et al. (2000)                 |
| `SimulatedBinaryCrossover`        | Crossover | Simulated binary crossover (SBX)                                                                 | Deb and Agrawal (1995)                   |
| `BoundedSimulatedBinaryCrossover` | Crossover | SBX whose spread shrinks near the bounds, with per-variable and swap probabilities               | Deb and Agrawal (1995)                   |
| `SinglePointCrossover`            | Crossover | Joins the head of one parent with the tail of the other                                          | Holland (1975)                           |
| `GaussianMutator`                 | Mutator   | Adds normal noise with standard deviation `MutationStrength` to selected `Positions`             | Rechenberg (1973); Schwefel (1981)       |
| `PolynomialMutator`               | Mutator   | Bounded polynomial mutation of selected `Positions`, clamped to the bounds                       | Deb and Goyal (1996)                     |
| `NonUniformMutator`               | Mutator   | Moves selected `Positions` toward a bound with decreasing strength over time                     | Michalewicz (1992)                       |
| `UniformMutator`                  | Mutator   | Resamples selected `Positions` uniformly within the bounds                                       | Michalewicz (1992)                       |
| `BreederGeneticAlgorithmMutator`  | Mutator   | Moves selected `Positions` by random fractions of `SearchIntervalFactor` times the bounds' width | Mühlenbein and Schlierkamp-Voosen (1993) |

## Integer vectors

Candidate `IntegerVector`, search space `IntegerVectorSearchSpace`. The rounded operators compute a real value, round it to the nearest integer and keep it within the bounds. A value halfway between two integers rounds to the even one.

| Operator                            | Role         | Does                                                             | Source                             |
| ----------------------------------- | ------------ | ---------------------------------------------------------------- | ---------------------------------- |
| `UniformDistributedCreator`         | Creator      | Draws each element uniformly within the bounds                   |                                    |
| `NormalDistributedCreator`          | Creator      | Draws each element from a rounded normal distribution            |                                    |
| `DiscreteCrossover`                 | Crossover    | Takes each element from a randomly chosen parent                 | Beyer and Schwefel (2002)          |
| `SinglePointCrossover`              | Crossover    | Joins the head of one parent with the tail of the other          | Holland (1975)                     |
| `RoundedBlendAlphaCrossover`        | Crossover    | Samples each element from the parents' range, widened by `Alpha` | Eshelman and Schaffer (1993)       |
| `RoundedBlendAlphaBetaCrossover`    | Crossover    | Like blend alpha, widened by `Alpha` and `Beta`                  | Herrera et al. (2003)              |
| `RoundedHeuristicCrossover`         | Crossover    | Steps from the worse parent past the better one                  | Wright (1991)                      |
| `RoundedLocalCrossover`             | Crossover    | A random weighted average per element                            | Dumitrescu et al. (2000)           |
| `RoundedUniformArithmeticCrossover` | Crossover    | A weighted average at selected `Positions`                       | Michalewicz (1992)                 |
| `UniformMutator`                    | Mutator      | Replaces selected `Positions` with uniform values                | Michalewicz (1992)                 |
| `RoundedNormalMutator`              | Mutator      | Adds rounded normal noise to selected `Positions`                | Rechenberg (1973); Schwefel (1981) |
| `SetElementNeighborhood`            | Neighborhood | Every other value within the bounds for every element            |                                    |

## Bool vectors

Candidate `BoolVector`, search space `BoolVectorSearchSpace`. `BitSwapMutator` and `BitSwapNeighborhood` are the exception. They work over `FixedCardinalityBoolVectorSearchSpace` only, and a run over that space refuses the other operators in this table. Operators that pass candidates on unchanged, such as `RandomCrossover`, work there too. [Select a fixed number of items](/guide/fundamentals/search-spaces#fixed-cardinality) shows how to use the mutator.

| Operator                  | Role         | Does                                                                      | Source                 |
| ------------------------- | ------------ | ------------------------------------------------------------------------- | ---------------------- |
| `RandomBoolVectorCreator` | Creator      | Sets each element with probability `SetProbability`                       |                        |
| `BitUniformCrossover`     | Crossover    | Takes each element from a randomly chosen parent                          | Syswerda (1989)        |
| `NPointCrossover`         | Crossover    | Alternates between parents at up to `NumberOfPoints` cuts, two by default | De Jong (1975)         |
| `BitFlipMutator`          | Mutator      | Flips the bits at selected `Positions`                                    | Eiben and Smith (2003) |
| `BitSwapMutator`          | Mutator      | Swaps one set and one cleared element, so the count of set elements stays | Manzoni et al. (2020)  |
| `BitFlipNeighborhood`     | Neighborhood | Every flip of one element                                                 |                        |
| `BitSwapNeighborhood`     | Neighborhood | Every swap of one set and one cleared element                             |                        |

## Permutations

Candidate `Permutation`, search space `PermutationSearchSpace`.

| Operator                        | Role         | Does                                                                          | Source                     |
| ------------------------------- | ------------ | ----------------------------------------------------------------------------- | -------------------------- |
| `RandomPermutationCreator`      | Creator      | Draws a uniformly random permutation                                          | Durstenfeld (1964)         |
| `OrderCrossover`                | Crossover    | Keeps a segment of one parent, fills the rest in the other's order            | Oliver et al. (1987)       |
| `EdgeRecombinationCrossover`    | Crossover    | Builds a child using neighbor relationships from both parents                 | Whitley et al. (1989)      |
| `CosaCrossover`                 | Crossover    | Reverses a circular segment to insert a successor edge from the second parent | Wendt (1995)               |
| `CyclicCrossover`               | Crossover    | Alternates the parent contributing each cycle                                 | Eiben and Smith (2003)     |
| `CyclicCrossover2`              | Crossover    | Takes one sampled cycle from the first parent and the rest from the second    | Affenzeller et al. (2009)  |
| `MaximalPreservativeCrossover`  | Crossover    | Extends a retained circular segment with unused parental successors           | Mühlenbein (1991)          |
| `OrderBasedCrossover`           | Crossover    | Transfers the relative order of selected values                               | Syswerda (1991)            |
| `OrderCrossover2`               | Crossover    | Keeps a segment and fills gaps in the second parent's linear order            | Affenzeller et al. (2009)  |
| `PartiallyMatchedCrossover`     | Crossover    | Copies a segment through swaps that preserve uniqueness                       | Goldberg and Lingle (1985) |
| `PositionBasedCrossover`        | Crossover    | Keeps sampled positions and fills gaps in the other parent's order            | Syswerda (1991)            |
| `UniformLikeCrossover`          | Crossover    | Chooses available parental values by position and fills gaps randomly         | Tate and Smith (1995)      |
| `SwapMutator`                   | Mutator      | Swaps the elements at two distinct positions                                  | Eiben and Smith (2003)     |
| `InversionMutator`              | Mutator      | Reverses a segment                                                            | Eiben and Smith (2003)     |
| `InsertionMutator`              | Mutator      | Moves one element to a sampled position                                       | Fogel (1988)               |
| `ScrambleMutator`               | Mutator      | Shuffles an inclusive random segment                                          | Syswerda (1991)            |
| `Swap3Mutator`                  | Mutator      | Rotates values at three distinct positions                                    |                            |
| `TranslocationMutator`          | Mutator      | Moves an inclusive segment within the remaining sequence                      | Michalewicz (1992)         |
| `TranslocationInversionMutator` | Mutator      | Reverses an inclusive segment and moves it within the remaining sequence      | Fogel (1993)               |
| `SwapNeighborhood`              | Neighborhood | Every swap of two elements                                                    |                            |
| `InversionNeighborhood`         | Neighborhood | Every reversal of a segment (2-opt)                                           | Croes (1958)               |
| `InsertionNeighborhood`         | Neighborhood | Every move of one element to another position                                 |                            |

## Expression trees

Candidate `ExpressionTree`, search space `ExpressionTreeSearchSpace`. [Symbolic expressions](/guide/domains/symbolic-expressions) and [Symbolic regression](/guide/domains/symbolic-regression) explain the settings and the numeric perturbations.

| Operator                         | Role      | Does                                                         | Source                 |
| -------------------------------- | --------- | ------------------------------------------------------------ | ---------------------- |
| `GrowTreeCreator`                | Creator   | Grows trees of mixed shape up to `MaximumDepth`              | Koza (1992)            |
| `FullTreeCreator`                | Creator   | Builds trees whose leaves all sit at `Depth`                 | Koza (1992)            |
| `RampedHalfAndHalfTreeCreator`   | Creator   | Mixes grow and full trees over a range of depths             | Koza (1992)            |
| `BalancedTreeCreator`            | Creator   | Builds trees of a requested length breadth-first             |                        |
| `ProbabilisticTreeCreator`       | Creator   | Probabilistic tree creation (PTC2) for a requested length    | Luke (2000)            |
| `SubtreeCrossover`               | Crossover | Replaces a subtree of one parent with a subtree of the other | Koza (1992)            |
| `SubtreeMutator`                 | Mutator   | Replaces a random subtree with a newly grown one             | Koza (1992)            |
| `ShrinkSubtreeMutator`           | Mutator   | Replaces an operation with a terminal                        | Poli et al. (2008)     |
| `NodeReplacementMutator`         | Mutator   | Replaces one symbol with another of the same arity           | Poli et al. (2008)     |
| `LocalPerturbationMutator`       | Mutator   | Perturbs constants and variable weights                      |                        |
| `NumericParameterFittingRefiner` | Refiner   | Fits the numeric parameters of a symbolic regression model   | Kommenda et al. (2013) |

## Any candidate

These operators work for every candidate type.

### Selectors

| Operator                           | Does                                                                                 | Source                                                   |
| ---------------------------------- | ------------------------------------------------------------------------------------ | -------------------------------------------------------- |
| `TournamentSelector`               | Picks the best of `TournamentSize` random candidates, a count or a share             | Goldberg and Deb (1991)                                  |
| `ProportionalSelector`             | Picks in proportion to quality                                                       | Goldberg and Deb (1991)                                  |
| `LinearRankSelector`               | Picks in proportion to rank                                                          | Baker (1985)                                             |
| `GeneralizedRankSelector`          | Picks by rank with a configurable `Pressure`                                         | Tate and Smith (1995); Misevičius and Rubliauskas (2009) |
| `RandomSelector`                   | Picks uniformly                                                                      |                                                          |
| `BestSelector`                     | Picks the best candidates                                                            |                                                          |
| `WorstSelector`                    | Picks the worst candidates                                                           |                                                          |
| `ParetoCrowdingTournamentSelector` | Tournament by Pareto rank, then crowding distance                                    | Deb et al. (2002)                                        |
| `EliteSelector`                    | Takes the best `Elites`, a count or a share, then asks another selector for the rest |                                                          |
| `DistinctParentPairsSelector`      | Asks another selector again when both parents of a pair have equal objective vectors | Gustafson et al. (2005)                                  |
| `OrderedParentPairsSelector`       | Puts the better candidate of each parent pair first                                  |                                                          |
| `GenderSpecificSelector`           | Pairs one candidate from each of two selectors                                       | Wagner and Affenzeller (2005)                            |
| `ObjectiveProjectingSelector`      | Runs another selector on one objective of a problem with several objectives          |                                                          |

### Replacers

| Operator                 | Does                                                                          | Source            |
| ------------------------ | ----------------------------------------------------------------------------- | ----------------- |
| `ElitismReplacer`        | Keeps the best of the offspring and the previous `Elites`, a count or a share | De Jong (1975)    |
| `PlusSelectionReplacer`  | Keeps the best of parents and offspring together                              | Schwefel (1981)   |
| `CommaSelectionReplacer` | Keeps the best offspring only                                                 | Schwefel (1981)   |
| `ParetoCrowdingReplacer` | Keeps candidates by Pareto rank, then crowding distance                       | Deb et al. (2002) |

### Evaluators and refiners

| Operator                     | Role      | Does                                                               |
| ---------------------------- | --------- | ------------------------------------------------------------------ |
| `ProblemEvaluator`           | Evaluator | Evaluates through the problem                                      |
| `CachingEvaluator`           | Evaluator | Reuses results for equal keys                                      |
| `LimitEvaluator`             | Evaluator | Returns a fallback objective after `MaximumEvaluations`            |
| `RepeatingEvaluator`         | Evaluator | Evaluates repeatedly and aggregates the results                    |
| `RelativeQualityEvaluator`   | Evaluator | Normalizes against a best-known objective vector                   |
| `RefinementEvaluator`        | Evaluator | Evaluates refined copies and discards them                         |
| `DecodingEvaluator`          | Evaluator | Decodes genotypes and evaluates the decoded candidates             |
| `MoveScoringEvaluator`       | Evaluator | Adds scores for a kind of move, `evaluator.WithMoveScores(scores)` |
| `ScoreVerifyingEvaluator`    | Evaluator | Compares every score with a full evaluation, for tests             |
| `NoChangeRefiner`            | Refiner   | Returns the candidates unchanged                                   |
| `IteratedRefiner`            | Refiner   | Applies a refiner to its own output                                |
| `ImprovementCheckingRefiner` | Refiner   | Keeps a refinement only if a criterion counts it as an improvement |
| `PipelineRefiner`            | Refiner   | Applies refiners in order                                          |
| `LocalSearchRefiner`         | Refiner   | Improves each candidate by a search, `search.AsLocalSearch()`      |

### Terminators

Name the candidate type when you create a terminator, as in `new AfterIterationsTerminator<RealVector>(100)`, or let the problem supply it with `AfterIterationsTerminator.For(problem, 100)`.

| Operator                          | Stops when                                            |
| --------------------------------- | ----------------------------------------------------- |
| `AfterIterationsTerminator`       | A number of iterations is reached                     |
| `AfterElapsedTimeTerminator`      | A time span has passed                                |
| `AfterOperatorCountTerminator`    | A counter reaches a count                             |
| `AfterOperatorDurationTerminator` | A duration reaches a time span                        |
| `TargetTerminator`                | A candidate reaches the target in every objective     |
| `StagnationTerminator`            | The objective has not improved for a number of states |
| `CancellationTokenTerminator`     | A token is canceled                                   |
| `AnyTerminator`                   | Any child terminator fires                            |
| `AllTerminator`                   | All child terminators fire                            |
| `NeverTerminator`                 | Never                                                 |

With several objectives, one candidate must be at least as good as the target in all of them to end the run. To stop when any objective reaches its value, combine one `TargetTerminator` per objective. Infinity leaves out a minimized objective, negative infinity a maximized one:

<<< ../../test/HeuristicLib.Tests.Docs/Reference/TerminatorDocumentationSpecs.cs#any-objective-target{csharp}

### Neighborhoods

These create the [neighborhood](/guide/fundamentals/operators#moves) of a local search from other operators. Each batch of a sample is one call of the mutator, so mix several mutators with `ChoosePerItemOperator`. `ChoosePerInvocationOperator` would choose one of them for the whole batch.

| Operator               | Role         | Does                                                              |
| ---------------------- | ------------ | ----------------------------------------------------------------- |
| `SampledNeighborhood`  | Neighborhood | Draws `Count` neighbors from a mutator, `mutator.Sampled(count)`  |
| `ShuffledNeighborhood` | Neighborhood | Lists the neighbors of another neighborhood in random order       |
| `UnionNeighborhood`    | Neighborhood | Lists the neighbors of several neighborhoods, one after the other |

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

## References

- Affenzeller, M., Wagner, S., Winkler, S. and Beham, A. (2009). [Genetic algorithms and genetic programming: Modern concepts and practical applications](https://doi.org/10.1201/9781420011326). Chapman and Hall/CRC.
- Baker, J. E. (1985). Adaptive selection methods for genetic algorithms. Proceedings of an International Conference on Genetic Algorithms and Their Applications, 101–111.
- Beyer, H.-G. and Schwefel, H.-P. (2002). [Evolution strategies: A comprehensive introduction](https://doi.org/10.1023/A:1015059928466). Natural Computing 1(1), 3–52.
- Croes, G. A. (1958). [A method for solving traveling-salesman problems](https://doi.org/10.1287/opre.6.6.791). Operations Research 6(6), 791–812.
- De Jong, K. A. (1975). An analysis of the behavior of a class of genetic adaptive systems. PhD thesis, University of Michigan.
- Deb, K. and Agrawal, R. B. (1995). [Simulated binary crossover for continuous search space](https://www.complex-systems.com/abstracts/v09_i02_a02/). Complex Systems 9(2), 115–148.
- Deb, K. and Goyal, M. (1996). A combined genetic adaptive search (GeneAS) for engineering design. Computer Science and Informatics 26(4), 30–45.
- Deb, K., Pratap, A., Agarwal, S. and Meyarivan, T. (2002). [A fast and elitist multiobjective genetic algorithm: NSGA-II](https://doi.org/10.1109/4235.996017). IEEE Transactions on Evolutionary Computation 6(2), 182–197.
- Dumitrescu, D., Lazzerini, B., Jain, L. C. and Dumitrescu, A. (2000). [Evolutionary computation](https://doi.org/10.1201/9781482273960). CRC Press.
- Durstenfeld, R. (1964). [Algorithm 235: Random permutation](https://doi.org/10.1145/364520.364540). Communications of the ACM 7(7), 420.
- Eiben, A. E. and Smith, J. E. (2003). [Introduction to evolutionary computing](https://doi.org/10.1007/978-3-662-05094-1). Springer.
- Eshelman, L. J. and Schaffer, J. D. (1993). [Real-coded genetic algorithms and interval-schemata](https://doi.org/10.1016/B978-0-08-094832-4.50018-0). Foundations of Genetic Algorithms 2, 187–202.
- Fogel, D. B. (1988). [An evolutionary approach to the traveling salesman problem](https://doi.org/10.1007/BF00202901). Biological Cybernetics 60(2), 139–144.
- Fogel, D. B. (1993). [Applying evolutionary programming to selected traveling salesman problems](https://doi.org/10.1080/01969729308961697). Cybernetics and Systems 24(1), 27–36.
- Goldberg, D. E. and Deb, K. (1991). [A comparative analysis of selection schemes used in genetic algorithms](https://doi.org/10.1016/B978-0-08-050684-5.50008-2). Foundations of Genetic Algorithms, 69–93.
- Goldberg, D. E. and Lingle, R., Jr. (1985). Alleles, loci, and the traveling salesman problem. Proceedings of an International Conference on Genetic Algorithms and Their Applications, 154–159.
- Gustafson, S., Burke, E. K. and Krasnogor, N. (2005). [On improving genetic programming for symbolic regression](https://doi.org/10.1109/CEC.2005.1554780). 2005 IEEE Congress on Evolutionary Computation 1, 912–919.
- Herrera, F., Lozano, M. and Sánchez, A. M. (2003). [A taxonomy for the crossover operator for real-coded genetic algorithms: An experimental study](https://doi.org/10.1002/int.10091). International Journal of Intelligent Systems 18(3), 309–338.
- Holland, J. H. (1975). Adaptation in natural and artificial systems: An introductory analysis with applications to biology, control, and artificial intelligence. University of Michigan Press.
- Kommenda, M., Kronberger, G., Winkler, S., Affenzeller, M. and Wagner, S. (2013). [Effects of constant optimization by nonlinear least squares minimization in symbolic regression](https://doi.org/10.1145/2464576.2482691). Proceedings of the 15th Annual Conference Companion on Genetic and Evolutionary Computation, 1121–1128.
- Koza, J. R. (1992). Genetic programming: On the programming of computers by means of natural selection. MIT Press.
- Luke, S. (2000). [Two fast tree-creation algorithms for genetic programming](https://doi.org/10.1109/4235.873237). IEEE Transactions on Evolutionary Computation 4(3), 274–283.
- Manzoni, L., Mariot, L. and Tuba, E. (2020). [Balanced crossover operators in genetic algorithms](https://doi.org/10.1016/j.swevo.2020.100646). Swarm and Evolutionary Computation 54, article 100646.
- Michalewicz, Z. (1992). [Genetic algorithms + data structures = evolution programs](https://doi.org/10.1007/978-3-662-02830-8). Springer.
- Misevičius, A. and Rubliauskas, D. (2009). [Testing of hybrid genetic algorithms for structured quadratic assignment problems](https://doi.org/10.15388/Informatica.2009.249). Informatica 20(2), 255–272.
- Mühlenbein, H. (1991). [Evolution in time and space: The parallel genetic algorithm](https://doi.org/10.1016/B978-0-08-050684-5.50023-9). Foundations of Genetic Algorithms, 316–337.
- Mühlenbein, H. and Schlierkamp-Voosen, D. (1993). [Predictive models for the breeder genetic algorithm I. Continuous parameter optimization](https://doi.org/10.1162/evco.1993.1.1.25). Evolutionary Computation 1(1), 25–49.
- Oliver, I. M., Smith, D. J. and Holland, J. R. C. (1987). A study of permutation crossover operators on the traveling salesman problem. Genetic Algorithms and Their Applications: Proceedings of the Second International Conference on Genetic Algorithms, 224–230.
- Poli, R., Langdon, W. B. and McPhee, N. F. (2008). A field guide to genetic programming. Lulu.com.
- Rechenberg, I. (1973). Evolutionsstrategie: Optimierung technischer Systeme nach Prinzipien der biologischen Evolution. Frommann-Holzboog.
- Schwefel, H.-P. (1981). Numerical optimization of computer models. Wiley.
- Syswerda, G. (1989). Uniform crossover in genetic algorithms. Proceedings of the Third International Conference on Genetic Algorithms, 2–9.
- Syswerda, G. (1991). Schedule optimization using genetic algorithms. In Davis, L. (ed.), Handbook of genetic algorithms, Van Nostrand Reinhold, 332–349.
- Tate, D. M. and Smith, A. E. (1995). [A genetic approach to the quadratic assignment problem](<https://doi.org/10.1016/0305-0548(93)E0020-T>). Computers & Operations Research 22(1), 73–83.
- Wagner, S. and Affenzeller, M. (2005). SexualGA: Gender-specific selection for genetic algorithms. Proceedings of the 9th World Multi-Conference on Systemics, Cybernetics and Informatics 4, 76–81.
- Wendt, O. (1995). [Tourenplanung durch Einsatz naturanaloger Verfahren: Integration von genetischen Algorithmen und Simulated Annealing](https://doi.org/10.1007/978-3-663-09046-5). Deutscher Universitätsverlag.
- Whitley, D., Starkweather, T. and Fuquay, D. (1989). Scheduling problems and traveling salesmen: The genetic edge recombination operator. Proceedings of the Third International Conference on Genetic Algorithms, 133–140.
- Wright, A. H. (1991). [Genetic algorithms for real parameter optimization](https://doi.org/10.1016/B978-0-08-050684-5.50016-1). Foundations of Genetic Algorithms, 205–218.
