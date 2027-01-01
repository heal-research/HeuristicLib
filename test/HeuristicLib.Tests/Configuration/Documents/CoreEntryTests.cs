using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Every core entry with its required inputs only, so saving also covers the defaults that the entry supplies itself.
public sealed class CoreEntryTests
{
    private const string Creator = """ {"type":"RealVector.UniformDistributedCreator"} """;
    private const string Crossover = """ {"type":"RealVector.DiscreteCrossover"} """;
    private const string Mutator = """ {"type":"RealVector.GaussianMutator","parameters":{"Positions":1,"MutationStrength":0.1}} """;
    private const string Selector = """ {"type":"RandomSelector"} """;
    private const string Counter = """ {"type":"Counter"} """;
    private const string Duration = """ {"type":"Duration"} """;
    private const string Refiner = """ {"type":"NoChangeOperator"} """;
    private const string Evaluator = """ {"type":"ProblemEvaluator"} """;
    private const string Condition = """ {"type":"OutsideSearchSpaceCondition"} """;
    private const string Terminator = """ {"type":"NeverTerminator"} """;
    private const string Algorithm = $$""" {"type":"GeneticAlgorithm","parameters":{"Creator":{{Creator}},"Crossover":{{Crossover}},"Mutator":{{Mutator}} } } """;

    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly (Type Slot, (string Id, string Parameters)[] Entries)[] Cases =
    [
        (typeof(IAlgorithm<RealVector>),
        [
            ("GeneticAlgorithm", $""" "Creator":{Creator},"Crossover":{Crossover},"Mutator":{Mutator} """),
            ("EvolutionStrategy", $""" "Creator":{Creator},"Mutator":{Mutator} """),
            ("NSGA2", $""" "Creator":{Creator},"Crossover":{Crossover},"Mutator":{Mutator} """),
            ("GSEMO", $""" "Creator":{Creator},"Mutator":{Mutator} """),
            ("OffspringSelectionGeneticAlgorithm", $""" "Creator":{Creator},"Crossover":{Crossover},"Mutator":{Mutator} """),
            ("AlpsGeneticAlgorithm", $""" "Creator":{Creator},"Crossover":{Crossover},"Mutator":{Mutator} """),
            ("IslandGeneticAlgorithm", $""" "Creator":{Creator},"Crossover":{Crossover},"Mutator":{Mutator} """),
            ("CMAEvolutionStrategy", ""),
            ("ParticleSwarmOptimization", ""),
            ("RandomSearch", $""" "Creator":{Creator} """),
            ("CycleAlgorithm", $""" "Algorithms":[{Algorithm}] """),
            ("SharingAlgorithm", $""" "ChildAlgorithm":{Algorithm},"Shared":[{Counter}] """),
            ("CountedAlgorithm", $""" "ChildAlgorithm":{Algorithm},"Counter":{Counter},"Observation":"Calls" """),
            ("NamedAlgorithm", $""" "ChildAlgorithm":{Algorithm},"Name":"search" """),
            ("PipelineAlgorithm", $""" "Algorithms":[{Algorithm}] """),
            ("StateTerminatedAlgorithm", $""" "Algorithm":{Algorithm},"Terminator":{Terminator} """),
            ("OperatorCountBudgetAlgorithm", $""" "Algorithm":{Algorithm},"Counter":{Counter},"MaximumCount":10 """),
            ("AlgorithmDurationBudgetAlgorithm", $$""" "Algorithm":{{Algorithm}},"MaximumDuration":{"Seconds":10} """),
            ("OperatorDurationBudgetAlgorithm", $$""" "Algorithm":{{Algorithm}},"Duration":{{Duration}},"MaximumDuration":{"Seconds":10} """),
            ("TimedAlgorithm", $""" "ChildAlgorithm":{Algorithm},"Duration":{Duration} """)
        ]),
        (typeof(IOperator<Creation, RealVector>),
        [
            ("RealVector.UniformDistributedCreator", ""),
            ("RealVector.NormalDistributedCreator", """ "Means":[1.0,2.0],"Sigmas":[0.5] """),
            ("MutatedOperator", $""" "ChildOperator":{Creator},"Mutator":{Mutator} """),
            ("RefinedOperator", $""" "ChildOperator":{Creator},"Refiner":{Refiner} """)
        ]),
        (typeof(IOperator<Crossover, RealVector>),
        [
            ("RealVector.BlendAlphaBetaCrossover", ""), ("RealVector.BlendAlphaCrossover", ""),
            ("RealVector.BoundedSimulatedBinaryCrossover", ""), ("RealVector.DiscreteCrossover", ""),
            ("RealVector.HeuristicCrossover", ""), ("RealVector.LocalCrossover", ""), ("RealVector.RandomConvexCrossover", ""),
            ("RealVector.SimulatedBinaryCrossover", ""), ("RealVector.SinglePointCrossover", ""),
            ("RealVector.UniformArithmeticCrossover", ""),
            ("RandomCrossover", ""), ("SelectFirstParentCrossover", ""), ("SelectSecondParentCrossover", ""),
            ("MutatedOperator", $""" "ChildOperator":{Crossover},"Mutator":{Mutator} """),
            ("RefinedOperator", $""" "ChildOperator":{Crossover},"Refiner":{Refiner} """)
        ]),
        (typeof(IOperator<Mutation, RealVector>),
        [
            ("RealVector.BreederGeneticAlgorithmMutator", ""), ("RealVector.PolynomialMutator", ""), ("RealVector.UniformMutator", ""),
            ("RealVector.GaussianMutator", """ "Positions":1,"MutationStrength":0.1 """),
            ("RealVector.NonUniformMutator", """ "MaximumIterations":100 """),
            ("PipelineOperator", $""" "ChildOperators":[{Mutator}] """),
            ("NoChangeOperator", ""),
            ("CountedOperator", $""" "ChildOperator":{Mutator},"Counter":{Counter} """),
            ("TimedOperator", $""" "ChildOperator":{Mutator},"Duration":{Duration} """),
            ("NamedOperator", $""" "ChildOperator":{Mutator},"Name":"mutation" """),
            ("ChoosePerItemOperator", $""" "ChildOperators":[{Mutator}],"Weights":[1.0] """),
            ("ChoosePerInvocationOperator", $""" "ChildOperators":[{Mutator}] """),
            ("RetryOperator", $""" "ChildOperator":{Mutator},"MaximumAttempts":3 """),
            ("CycleOperator", $""" "ChildOperators":[{Mutator}] """),
            ("TriggeredOperator", $$""" "ChildOperator":{{Mutator}},"Trigger":{"type":"EveryNthIterationTrigger","parameters":{"Interval":5} },"Otherwise":{"type":"NoChangeOperator"} """),
            ("BestOfOperator", $""" "ChildOperator":{Mutator},"Trials":3 """),
            ("ImprovementCheckingOperator", $""" "ChildOperator":{Mutator} """),
            ("RefinedOperator", $""" "ChildOperator":{Mutator},"Refiner":{Refiner} """),
            ("RefinementMutator", $""" "Refiner":{Refiner} """),
            ("CreationMutator", $""" "Creator":{Creator} """),
            ("CrossoverMutator", $""" "Crossover":{Crossover},"PartnerCreator":{Creator} """),
            ("ConditionalOperator", $$""" "ChildOperator":{{Mutator}},"Condition":{{Condition}},"Otherwise":{"type":"NoChangeOperator"} """)
        ]),
        (typeof(IOperator<Creation, IntegerVector>),
        [
            ("IntegerVector.UniformDistributedCreator", ""),
            ("IntegerVector.NormalDistributedCreator", """ "Means":[1.0,2.0],"Sigmas":[0.5] """)
        ]),
        (typeof(IOperator<Crossover, IntegerVector>),
        [
            ("IntegerVector.DiscreteCrossover", ""), ("IntegerVector.RoundedBlendAlphaBetaCrossover", ""),
            ("IntegerVector.RoundedBlendAlphaCrossover", ""), ("IntegerVector.RoundedHeuristicCrossover", ""),
            ("IntegerVector.RoundedLocalCrossover", ""), ("IntegerVector.RoundedUniformArithmeticCrossover", ""),
            ("IntegerVector.SinglePointCrossover", "")
        ]),
        (typeof(IOperator<Mutation, IntegerVector>), [("IntegerVector.RoundedNormalMutator", ""), ("IntegerVector.UniformMutator", "")]),
        (typeof(IOperator<Creation, BoolVector>), [("BoolVector.RandomBoolVectorCreator", "")]),
        (typeof(IOperator<Crossover, BoolVector>), [("BoolVector.BitUniformCrossover", ""), ("BoolVector.NPointCrossover", "")]),
        (typeof(IOperator<Mutation, BoolVector>), [("BoolVector.BitFlipMutator", ""), ("BoolVector.BitSwapMutator", "")]),
        (typeof(IOperator<Creation, Permutation>), [("Permutation.RandomPermutationCreator", "")]),
        (typeof(IOperator<Crossover, Permutation>),
        [
            ("Permutation.CosaCrossover", ""), ("Permutation.CyclicCrossover", ""), ("Permutation.CyclicCrossover2", ""),
            ("Permutation.EdgeRecombinationCrossover", ""), ("Permutation.MaximalPreservativeCrossover", ""),
            ("Permutation.OrderBasedCrossover", ""), ("Permutation.OrderCrossover", ""), ("Permutation.OrderCrossover2", ""),
            ("Permutation.PartiallyMatchedCrossover", ""), ("Permutation.PositionBasedCrossover", ""),
            ("Permutation.UniformLikeCrossover", "")
        ]),
        (typeof(IOperator<Mutation, Permutation>),
        [
            ("Permutation.InsertionMutator", ""), ("Permutation.InversionMutator", ""), ("Permutation.ScrambleMutator", ""),
            ("Permutation.Swap3Mutator", ""), ("Permutation.SwapMutator", ""), ("Permutation.TranslocationInversionMutator", ""),
            ("Permutation.TranslocationMutator", "")
        ]),
        (typeof(IOperator<Selection, RealVector>),
        [
            ("BestSelector", ""), ("WorstSelector", ""), ("RandomSelector", ""), ("LinearRankSelector", ""), ("ProportionalSelector", ""),
            ("GeneralizedRankSelector", """ "Pressure":1.5 """),
            ("TournamentSelector", """ "TournamentSize":2 """),
            ("ParetoCrowdingTournamentSelector", """ "DominateOnEqualities":true """),
            ("EliteSelector", $""" "SelectorForRemaining":{Selector} """),
            ("GenderSpecificSelector", $""" "FemaleSelector":{Selector},"MaleSelector":{Selector} """),
            ("ObjectiveProjectingSelector", $""" "Selector":{Selector},"Objective":0 """),
            ("OrderedParentPairsSelector", $""" "ChildOperator":{Selector} """),
            ("DistinctParentPairsSelector", $""" "ChildOperator":{Selector},"MaximumAttempts":10 """),
            ("MixedSelector", $""" "ChildOperators":[{Selector}] """),
            ("PreselectingSelector", $""" "Selector":{Selector},"Preselector":{Selector},"PoolSize":5 """)
        ]),
        (typeof(IOperator<Replacement, RealVector>),
        [
            ("CommaSelectionReplacer", ""), ("PlusSelectionReplacer", ""),
            ("ElitismReplacer", """ "Elites":1 """),
            ("ParetoCrowdingReplacer", """ "DominateOnEqualities":true """),
            ("SelectionReplacer", $""" "Selector":{Selector},"PreviousPopulationCompetes":true """)
        ]),
        (typeof(IOperator<Evaluation, RealVector>),
        [
            ("ProblemEvaluator", ""),
            ("LimitEvaluator", """ "ChildOperator":{"type":"ProblemEvaluator"},"MaximumEvaluations":100 """),
            ("RelativeQualityEvaluator", """ "ChildOperator":{"type":"ProblemEvaluator"},"BestKnown":[1.0] """),
            ("RefinementEvaluator", $""" "Refiner":{Refiner} """),
            ("RepeatingEvaluator", """ "ChildOperator":{"type":"ProblemEvaluator"},"Repetitions":3 """),
            ("ConditionalOperator", $""" "ChildOperator":{Evaluator},"Condition":{Condition},"Otherwise":{Evaluator} """),
            ("CachingEvaluator", """ "ChildOperator":{"type":"ProblemEvaluator"} """),
            ("KeyedCachingEvaluator", """ "ChildOperator":{"type":"ProblemEvaluator"},"KeySelector":{"type":"IdentityCacheKeySelector"} """),
            ("ObservedOperator", $$""" "ChildOperator":{"type":"ProblemEvaluator"},"Observation":"Evaluation","Receiver":{"type":"BestSoFarAnalyzer","parameters":{"Evaluations":{{Counter}} } } """)
        ]),
        (typeof(IOperator<Refinement, RealVector>),
        [
            ("NoChangeOperator", ""),
            ("ImprovementCheckingOperator", $""" "ChildOperator":{Refiner} """),
            ("IteratedOperator", $""" "ChildOperator":{Refiner},"Iterations":2 """),
            ("MutationRefiner", $""" "Mutator":{Mutator} """),
            ("ConditionalOperator", $$""" "ChildOperator":{{Refiner}},"Condition":{{Condition}},"Otherwise":{"type":"NoChangeOperator"} """)
        ]),
        (typeof(IOperator<Interception<PopulationState<RealVector>>, RealVector>),
        [
            ("NoChangeOperator", "")
        ]),
        (typeof(IOperator<Termination, RealVector>),
        [
            ("NeverTerminator", ""), ("StagnationTerminator", ""),
            ("AfterIterationsTerminator", """ "MaximumIterations":10 """),
            ("AfterOperatorCountTerminator", $""" "Counter":{Counter},"MaximumCount":10 """),
            ("AfterElapsedTimeTerminator", """ "MaximumElapsedTime":{"Seconds":10} """),
            ("AfterOperatorDurationTerminator", $$""" "Duration":{{Duration}},"MaximumDuration":{"Seconds":10} """),
            ("TargetTerminator", """ "Target":[1.0] """),
            ("AllTerminator", $""" "ChildOperators":[{Terminator}] """),
            ("AnyTerminator", $""" "ChildOperators":[{Terminator}] """)
        ]),
        (typeof(ITrigger),
        [
            ("EveryNthIterationTrigger", """ "Interval":5 """),
            ("OnChangeTrigger", """ "Clock":{"type":"ElapsedClock"} """)
        ]),
        (typeof(IClock<long>), [("CounterClock", $""" "Counter":{Counter} """)]),
        (typeof(IClock<TimeSpan>), [("DurationClock", $""" "Duration":{Duration} """), ("ElapsedClock", "")]),
        (typeof(IObservationReceiver<EvaluationObservation<RealVector>>), [("BestSoFarAnalyzer", $""" "Evaluations":{Counter} """)]),
        (typeof(TraceRetention),
        [
            ("EveryObservationRetention", ""), ("EveryNthRetention", """ "Interval":10 """), ("OnChangeRetention", ""), ("LatestOnlyRetention", "")
        ]),
        (typeof(IObjectiveVectorAggregator),
        [
            ("MeanObjectiveVectorAggregator", ""), ("MedianObjectiveVectorAggregator", ""),
            ("BestObjectiveVectorAggregator", ""), ("WorstObjectiveVectorAggregator", "")
        ]),
        (typeof(IImprovementCriterion),
        [
            ("StrictlyBetterCriterion", ""), ("NotWorseCriterion", ""), ("DominanceCriterion", ""),
            ("MinimumImprovementCriterion", """ "Delta":0.25 """), ("MinimumRelativeImprovementCriterion", """ "Fraction":0.25 """)
        ]),
        (typeof(ComparisonFactor),
        [
            ("FixedComparisonFactor", """ "Value":0.8 """), ("LinearComparisonFactor", """ "Start":0.0,"End":1.0 """)
        ]),
        (typeof(AgingScheme),
        [
            ("LinearAgingScheme", ""), ("FibonacciAgingScheme", ""), ("PolynomialAgingScheme", ""), ("ExponentialAgingScheme", "")
        ]),
        (typeof(MigrationTopology), [("RingMigrationTopology", ""), ("FullyConnectedMigrationTopology", "")]),
        (typeof(SwarmTopology), [("GlobalSwarmTopology", ""), ("RingSwarmTopology", ""), ("RandomSwarmTopology", "")]),
        (typeof(ICandidateCondition<RealVector>), [("InSearchSpaceCondition", ""), ("OutsideSearchSpaceCondition", "")]),
        (typeof(ICacheKeySelector<RealVector, RealVector>), [("IdentityCacheKeySelector", "")]),
        (typeof(ScaleAdaptation), [("ScaleAdaptation", "")]),
        (typeof(OffsetAdaptation), [("OffsetAdaptation", "")]),
        (typeof(Counter), [("Counter", "")]),
        (typeof(Duration), [("Duration", "")])
    ];

    public static TheoryData<string, Type, string> Entries
    {
        get
        {
            var rows = new TheoryData<string, Type, string>();
            foreach (var (slot, entries) in Cases)
            {
                foreach (var (id, parameters) in entries)
                    rows.Add(id, slot, parameters);
            }
            return rows;
        }
    }

    [Theory]
    [MemberData(nameof(Entries), DisableDiscoveryEnumeration = true)]
    public void AnEntrySurvivesSavingAndLoading(string id, Type slot, string parameters)
    {
        var document = ConfigurationJson.Read($$"""{"version":1,"root":{"type":"{{id}}","parameters":{ {{parameters}} } } }""");

        var saved = Catalog.Export(Catalog.Build(document, slot));
        var loaded = Catalog.Build(ConfigurationJson.Read(ConfigurationJson.Write(saved)), slot);

        saved.Root.ShouldBeOfType<ConfigurationDefinition>().Type.ShouldBe(id);
        Catalog.Export(loaded).ShouldBe(saved);
    }

    [Theory]
    [MemberData(nameof(Entries), DisableDiscoveryEnumeration = true)]
    public void ADescribedDefaultIsTheValueThatAnOmittedInputGets(string id, Type slot, string parameters)
    {
        var document = ConfigurationJson.Read($$"""{"version":1,"root":{"type":"{{id}}","parameters":{ {{parameters}} } } }""");
        var built = Catalog.Build(document, slot);
        var description = Catalog.Describe(id).Bind(built.GetType());

        foreach (var input in description.Parameters.Values.Where(input => !input.IsRequired && !document.Root.Parameters.ContainsKey(input.Name)))
            (input.Name, input.HasKnownDefault, input.DefaultValue).ShouldBe((input.Name, true, built.GetParameterValue(input.Name)));
    }

    // A handwritten declaration that forgets IsNullable would make a saved null fail to load.
    [Theory]
    [MemberData(nameof(Entries), DisableDiscoveryEnumeration = true)]
    public void AParameterThatHoldsNullIsNullable(string id, Type slot, string parameters)
    {
        var document = ConfigurationJson.Read($$"""{"version":1,"root":{"type":"{{id}}","parameters":{ {{parameters}} } } }""");

        var empty = Catalog.Build(document, slot).GetParameterValues().Where(value => value.Value is null).ToList();

        empty.Where(value => !value.Parameter.IsNullable).Select(value => value.Path).ShouldBeEmpty();
    }

    // The query and the schema decide from types alone, so the check of the built instance shows whether they are right.
    [Theory]
    [InlineData(typeof(RealVector), typeof(BoundedRealVectorSearchSpace))]
    [InlineData(typeof(RealVector), typeof(ISearchSpace<RealVector>))]
    [InlineData(typeof(IntegerVector), typeof(IntegerVectorSearchSpace))]
    [InlineData(typeof(IntegerVector), typeof(ISearchSpace<IntegerVector>))]
    [InlineData(typeof(BoolVector), typeof(BoolVectorSearchSpace))]
    [InlineData(typeof(BoolVector), typeof(ISearchSpace<BoolVector>))]
    [InlineData(typeof(Permutation), typeof(PermutationSearchSpace))]
    [InlineData(typeof(Permutation), typeof(ISearchSpace<Permutation>))]
    public void AProblemQueryAgreesWithTheBuiltEntries(Type candidate, Type searchSpace)
    {
        var problem = new ProblemSignature(searchSpace, typeof(IProblem<,>).MakeGenericType(candidate, searchSpace));
        Type[] states =
        [
            typeof(PopulationState<>).MakeGenericType(candidate), typeof(OffspringSelectionState<>).MakeGenericType(candidate),
            typeof(AlpsState<>).MakeGenericType(candidate), typeof(IslandState<>).MakeGenericType(candidate),
            typeof(SingleSolutionState<>).MakeGenericType(candidate), typeof(CMAEvolutionStrategyState), typeof(ParticleSwarmState),
            typeof(ISearchState)
        ];

        foreach (var (slot, entries) in Cases.Where(slot => IsRoleFor(slot.Slot, candidate)))
        {
            var schema = Catalog.ToJsonSchema(slot, problem);
            var matches = Catalog.FindCompatible(slot, problem).ToDictionary(match => match.Description.Id);
            foreach (var (id, parameters) in entries)
            {
                var document = $$"""{"version":1,"root":{"type":"{{id}}","parameters":{ {{parameters}} } } }""";
                var built = Catalog.Build(ConfigurationJson.Read(document), slot);

                var runs = states.Count(state => new ExecutionSignature(problem.SearchSpace, problem.Problem, state).Supports(built));

                var match = matches[id];
                if (match.Compatibility != ConfigurationCompatibility.Conditional)
                    (match.Compatibility == ConfigurationCompatibility.Compatible).ShouldBe(runs > 0, id);
                // The answer may only depend on the search state when the states differ.
                if (match.Reason?.Code == ConfigurationCodes.ExecutionUnknown)
                    runs.ShouldBeInRange(1, states.Length - 1, id);
                if (runs > 0)
                {
                    JsonSchemaEvaluator.Accepts(schema, document).ShouldBeTrue(id);
                    // The saved form also holds the children that the entry supplies itself.
                    JsonSchemaEvaluator.Accepts(schema, ConfigurationJson.Write(Catalog.Export(built))).ShouldBeTrue(id);
                }
            }
        }

        static bool IsRoleFor(Type slot, Type candidate)
        {
            return slot.GetInterfaces().Append(slot).Any(contract => contract == typeof(IAlgorithm<>).MakeGenericType(candidate)
                || contract == typeof(IOperator<>).MakeGenericType(candidate));
        }
    }

    // Without a limit, the budget would stop its algorithm after the first state.
    [Theory]
    [InlineData("AlgorithmDurationBudgetAlgorithm")]
    [InlineData("OperatorDurationBudgetAlgorithm")]
    public void ADurationBudgetRequiresItsLimit(string id)
    {
        Catalog.Describe(id).Parameters["MaximumDuration"].IsRequired.ShouldBeTrue();
    }

    // No core analyzer that can be saved observes an algorithm. PlacedAnalyzerTests saves this wrapper with a consumer's analyzer.
    [Fact]
    public void EveryCoreEntryHasACase()
    {
        // An operator for several operations has a case for each role it is checked in.
        Cases.SelectMany(slot => slot.Entries).Select(entry => entry.Id).Distinct().Append("ObservedAlgorithm").ShouldBe(Catalog.Types.Keys, ignoreOrder: true);
    }
}
