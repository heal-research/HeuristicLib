# Configuration catalogs

A catalog decides which configurations a host offers to users, editors and saved files. Create it from trusted assemblies, restrict it to the choices you support and check its declarations before you use it.

The examples of this section build one search: a genetic algorithm for `IAlgorithm<RealVector>` that mutates one position with Gaussian noise of strength 0.1, run on the four-dimensional Sphere problem.

::: details Namespaces for the examples
<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#imports{csharp}
:::

## Discover the entries

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#catalog-discover{csharp}

`Discover` scans the public types of the assemblies you pass. Pass several assemblies to combine the library with your own components. A type takes part when it declares its own `[Configuration("id")]`. A derived type does not inherit the identifier of its base and needs one of its own.

`Types` maps each identifier to its type. A generic configuration appears as its definition, such as `GeneticAlgorithm<>`, until a slot binds its type arguments. The same scan collects the named options of semantic choices, which `Options` lists, and the setting converters marked with `[ConfigurationConverter]`.

The core assembly exposes these entries:

- **Algorithms:** `GeneticAlgorithm`, `OffspringSelectionGeneticAlgorithm`, `EvolutionStrategy`, `NSGA2`, `GSEMO`, `AlpsGeneticAlgorithm`, `IslandGeneticAlgorithm`, `CMAEvolutionStrategy`, `ParticleSwarmOptimization`, `RandomSearch`, `CycleAlgorithm`, `PipelineAlgorithm`, `SharingAlgorithm`, `StateTerminatedAlgorithm`, `OperatorCountBudgetAlgorithm`, `OperatorDurationBudgetAlgorithm`, `AlgorithmDurationBudgetAlgorithm`, `CountedAlgorithm`, `TimedAlgorithm`, `NamedAlgorithm`, `ObservedAlgorithm`.
- **Real-vector creators:** `RealVector.NormalDistributedCreator`, `RealVector.UniformDistributedCreator`.
- **Real-vector crossovers:** `RealVector.BlendAlphaBetaCrossover`, `RealVector.BlendAlphaCrossover`, `RealVector.BoundedSimulatedBinaryCrossover`, `RealVector.DiscreteCrossover`, `RealVector.HeuristicCrossover`, `RealVector.LocalCrossover`, `RealVector.RandomConvexCrossover`, `RealVector.SimulatedBinaryCrossover`, `RealVector.SinglePointCrossover`, `RealVector.UniformArithmeticCrossover`.
- **Real-vector mutators:** `RealVector.BreederGeneticAlgorithmMutator`, `RealVector.GaussianMutator`, `RealVector.NonUniformMutator`, `RealVector.PolynomialMutator`, `RealVector.UniformMutator`.
- **Integer-vector creators:** `IntegerVector.NormalDistributedCreator`, `IntegerVector.UniformDistributedCreator`.
- **Integer-vector crossovers:** `IntegerVector.DiscreteCrossover`, `IntegerVector.RoundedBlendAlphaBetaCrossover`, `IntegerVector.RoundedBlendAlphaCrossover`, `IntegerVector.RoundedHeuristicCrossover`, `IntegerVector.RoundedLocalCrossover`, `IntegerVector.RoundedUniformArithmeticCrossover`, `IntegerVector.SinglePointCrossover`.
- **Integer-vector mutators:** `IntegerVector.RoundedNormalMutator`, `IntegerVector.UniformMutator`.
- **Boolean-vector operators:** `BoolVector.RandomBoolVectorCreator`, `BoolVector.BitUniformCrossover`, `BoolVector.NPointCrossover`, `BoolVector.BitFlipMutator`, `BoolVector.BitSwapMutator`.
- **Permutation creator:** `Permutation.RandomPermutationCreator`.
- **Permutation crossovers:** `Permutation.CosaCrossover`, `Permutation.CyclicCrossover`, `Permutation.CyclicCrossover2`, `Permutation.EdgeRecombinationCrossover`, `Permutation.MaximalPreservativeCrossover`, `Permutation.OrderBasedCrossover`, `Permutation.OrderCrossover`, `Permutation.OrderCrossover2`, `Permutation.PartiallyMatchedCrossover`, `Permutation.PositionBasedCrossover`, `Permutation.UniformLikeCrossover`.
- **Permutation mutators:** `Permutation.InsertionMutator`, `Permutation.InversionMutator`, `Permutation.ScrambleMutator`, `Permutation.Swap3Mutator`, `Permutation.SwapMutator`, `Permutation.TranslocationInversionMutator`, `Permutation.TranslocationMutator`.
- **Selectors:** `BestSelector`, `WorstSelector`, `RandomSelector`, `TournamentSelector`, `ProportionalSelector`, `LinearRankSelector`, `GeneralizedRankSelector`, `ParetoCrowdingTournamentSelector`, `EliteSelector`, `GenderSpecificSelector`, `ObjectiveProjectingSelector`, `OrderedParentPairsSelector`, `DistinctParentPairsSelector`, `MixedSelector`, `PreselectingSelector`.
- **Replacers:** `CommaSelectionReplacer`, `PlusSelectionReplacer`, `ElitismReplacer`, `ParetoCrowdingReplacer`.
- **Crossovers and mutators for any candidate:** `RandomCrossover`, `SelectFirstParentCrossover`, `SelectSecondParentCrossover`, `NoChangeMutator`, `ImprovementCheckingMutator`.
- **Evaluators and refiners:** `ProblemEvaluator`, `RefinementEvaluator`, `LimitEvaluator`, `RelativeQualityEvaluator`, `RepeatingEvaluator`, `CachingEvaluator`, `KeyedCachingEvaluator`, `NoChangeRefiner`, `ImprovementCheckingRefiner`.
- **Terminators:** `AfterIterationsTerminator`, `AfterOperatorCountTerminator`, `AfterElapsedTimeTerminator`, `AfterOperatorDurationTerminator`, `TargetTerminator`, `StagnationTerminator`, `NeverTerminator`, `AllTerminator`, `AnyTerminator`.
- **Interceptors:** `IdentityInterceptor`.
- **Wrappers for any operator:** `CountedOperator`, `TimedOperator`, `NamedOperator`, `RetryOperator`, `ObservedOperator`.
- **Choices between operators:** `ChoosePerItemOperator`, `ChoosePerInvocationOperator`.
- **Sequences, turns and trials:** `PipelineOperator`, `IteratedOperator`, `CycleOperator`, `TriggeredOperator`, `BestOfOperator`.
- **Operators with a following mutation or refinement:** `MutatedCreator`, `RefinedCreator`, `MutatedCrossover`, `RefinedCrossover`, `RefinedMutator`.
- **Operators in another role:** `MutationRefiner`, `RefinementMutator`, `CreationMutator`, `CrossoverMutator`, `SelectionReplacer`.
- **Operators for matching candidates:** `ConditionalMutator`, `ConditionalRefiner`, `ConditionalEvaluator`, `InSearchSpaceCondition`, `OutsideSearchSpaceCondition`.
- **Measurement:** `Counter`, `Duration`, `CounterClock`, `DurationClock`, `ElapsedClock`.
- **Analysis:** `BestSoFarAnalyzer`, `EveryObservationRetention`, `EveryNthRetention`, `OnChangeRetention`, `LatestOnlyRetention`.
- **Triggers and adaptations:** `EveryNthIterationTrigger`, `OnChangeTrigger`, `ScaleAdaptation`, `OffsetAdaptation`.
- **Aggregators for repeated evaluations:** `MeanObjectiveVectorAggregator`, `MedianObjectiveVectorAggregator`, `BestObjectiveVectorAggregator`, `WorstObjectiveVectorAggregator`.
- **Improvement criteria:** `DefaultImprovementCriterion`, `StrictlyBetterCriterion`, `NotWorseCriterion`, `DominanceCriterion`, `MinimumImprovementCriterion`, `MinimumRelativeImprovementCriterion`.
- **Comparison factors for offspring selection:** `FixedComparisonFactor`, `LinearComparisonFactor`.
- **Aging schemes for age layers:** `LinearAgingScheme`, `FibonacciAgingScheme`, `PolynomialAgingScheme`, `ExponentialAgingScheme`.
- **Migration topologies for islands:** `RingMigrationTopology`, `FullyConnectedMigrationTopology`.
- **Topologies for particle swarms:** `GlobalSwarmTopology`, `RingSwarmTopology`, `RandomSwarmTopology`.
- **Cache key selector:** `IdentityCacheKeySelector`.
- **Options:** `Calls` and `Iterations`, the observations that a `CountedAlgorithm` counts and an `ObservedAlgorithm` records, and `Creation`, `Crossover`, `Evaluation`, `Interception`, `Mutation`, `Refinement`, `Replacement`, `Selection` and `Termination`, the observations that an `ObservedOperator` records.

`CachingEvaluator` uses the candidate itself as the cache key, unless its `KeySelector` maps it to another candidate. `KeyedCachingEvaluator` is the `CachingEvaluator<TCandidate, TKey>`, whose required key selector can return a key of any type and is usually one of your own.

Your own components join when you pass their assembly. [Authoring discoverable configurations](/extend/configuration) shows how to declare them.

## Trust what you scan

Pass only assemblies you trust. Discovery creates the converters it finds. Reading the defaults of a description and building a document run the constructors and property initializers of the types involved.

A document never names an assembly or a CLR type. It can only select identifiers that your catalog exposes, so the catalog is the boundary of what a file or a user can construct.

## Restrict the catalog

A host often supports fewer choices than its assemblies provide. `Where` keeps the entries for which your predicate returns true. This host offers one algorithm and one operator for each of its slots:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#catalog-restrict{csharp}

The restricted catalog applies to everything you do with it: descriptions, compatibility queries, construction and export. For the mutation slot of the genetic algorithm it offers only `RealVector.GaussianMutator`. The original catalog keeps all its entries.

`Where` keeps the options and converters. Use `WhereOption` to remove an option by name or type, for example to stop offering `Iterations`.

Call `Validate()` after filtering. It describes every remaining entry and reports each declaration error with the entry's identifier, including a choice that has no option left. Duplicate identifiers already fail `Discover`, because the catalog could not tell the types apart.

## Keep the defaults in the catalog

A configuration can supply a child that the document omits. The genetic algorithm creates a `TournamentSelector` and a `ProblemEvaluator` when a document names no selector or evaluator. Those types must be in the catalog too:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#catalog-default-child{csharp}

With this catalog, `CheckBuild` accepts the complete document from [Constructing configurations](./construction), because the document never mentions a selector. `Build` then fails at `Selector`: the algorithm received a tournament selector, which the catalog does not expose. Leaving a slot out therefore cannot bypass the host's selection.

## Add a setting type

Numbers, Boolean values, text, characters and enumerations are built-in setting types. The core assembly adds converters for `RealVector`, `ObjectiveVector`, `ValueArray<double>`, `CountOrFraction` and `TimeSpan`, so scan it when your settings use them.

For a setting type from an assembly you do not scan, or a converter that needs constructor arguments, call `catalog.WithConverter(converter)`. It returns a new catalog and leaves the original unchanged. Use the returned catalog for descriptions, export and construction. [Advanced configuration authoring](/extend/configuration-advanced) shows how to write a converter and declare options.

## Next step

[Inspect a configuration](./descriptions) to see which settings and children an entry needs before you choose it.
