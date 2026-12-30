using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.Consumer;
using static HEAL.HeuristicLib.Configuration.ConfigurationCompatibility;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Queries that know the problem but not the search state, which depends on the algorithm.
public sealed class ProblemMatchTests
{
    private static readonly ConfigurationCatalog Library = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly ConfigurationCatalog Consumer = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(ProblemMatchTests).Assembly);

    private static readonly ProblemSignature Bounded = ProblemSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem>();

    // Without bounds, Gaussian mutation and CMA-ES cannot run.
    private static readonly ProblemSignature Broad =
        ProblemSignature.For<ISearchSpace<RealVector>, IProblem<RealVector, ISearchSpace<RealVector>>>();

    private static ProblemSignature Problem(bool bounded) => bounded ? Bounded : Broad;

    private static (ConfigurationCompatibility, string?) Decision(IEnumerable<ConfigurationMatch> matches, string id)
    {
        var match = matches.Single(match => match.Description.Id == id);
        return (match.Compatibility, match.Reason?.Code);
    }

    private static ConfigurationDocument Draft(string id, params (string, Value)[] parameters) => new(new ConfigurationDefinition(id, [.. parameters]));

    // Each algorithm answers as if the host had named the search state of that algorithm.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EachAlgorithmIsCheckedWithTheSearchStateItDeclares(bool bounded)
    {
        var problem = Problem(bounded);
        var matches = Library.FindCompatible(typeof(IAlgorithm<RealVector>), problem);
        (string Id, Type State)[] algorithms =
        [
            ("GeneticAlgorithm", typeof(PopulationState<RealVector>)),
            ("NSGA2", typeof(PopulationState<RealVector>)),
            ("OffspringSelectionGeneticAlgorithm", typeof(OffspringSelectionState<RealVector>)),
            ("CMAEvolutionStrategy", typeof(CMAEvolutionStrategyState))
        ];

        foreach (var (id, state) in algorithms)
        {
            var complete = Library.FindCompatible(typeof(IAlgorithm<RealVector>), new ExecutionSignature(problem.SearchSpace, problem.Problem, state));
            Decision(matches, id).ShouldBe(Decision(complete, id), id);
        }
        Decision(matches, "OffspringSelectionGeneticAlgorithm").ShouldBe((Conditional, ConfigurationCodes.ChildrenRequired));
        (Decision(matches, "CMAEvolutionStrategy").Item1 == Incompatible).ShouldBe(!bounded);
        Decision(matches, "CountedAlgorithm").ShouldBe((Conditional, ConfigurationCodes.UnresolvedType));
    }

    [Theory]
    [InlineData("GeneticAlgorithm", "Mutator")]
    [InlineData("OffspringSelectionGeneticAlgorithm", "Mutator")]
    [InlineData("CountedAlgorithm", "ChildAlgorithm.Mutator")]
    [InlineData("CycleAlgorithm", "Algorithms[0].Mutator")]
    public void ASlotOfADraftIsCheckedAgainstTheProblemOfTheRoot(string root, string path)
    {
        var inner = new ConfigurationDefinition("GeneticAlgorithm");
        var draft = root switch
        {
            "CountedAlgorithm" => Draft(root, ("ChildAlgorithm", inner), ("Observation", "Calls")),
            "CycleAlgorithm" => Draft(root, ("Algorithms", new Value.Sequence([inner]))),
            _ => Draft(root)
        };

        Decision(Library.FindCompatible<IAlgorithm<RealVector>>(draft, path, Bounded), "RealVector.GaussianMutator").ShouldBe((Compatible, null));
        Decision(Library.FindCompatible(draft, path, typeof(IAlgorithm<RealVector>), Broad), "RealVector.GaussianMutator")
            .ShouldBe((Incompatible, ValidationCodes.UnsupportedExecution));
    }

    // The refiner replaces only the search state, for its search as well as for the evaluator of the starts.
    [Theory]
    [InlineData("Search.Neighborhood.Mutator")]
    [InlineData("Evaluator.Refiner.Search.Neighborhood.Mutator")]
    public void ALocalSearchKeepsTheProblemOfTheRoot(string path)
    {
        var search = new ConfigurationDefinition("HillClimber", [("Neighborhood", new ConfigurationDefinition("SampledNeighborhood"))]);
        var evaluator = new ConfigurationDefinition(
            "RefinementEvaluator", [("Refiner", new ConfigurationDefinition("LocalSearchRefiner", [("Search", search)]))]);
        var draft = Draft("LocalSearchRefiner", ("Search", search), ("Evaluator", evaluator));

        Decision(Library.FindCompatible<IOperator<Refinement, RealVector>>(draft, path, Bounded), "RealVector.GaussianMutator")
            .ShouldBe((Compatible, null));
        Decision(Library.FindCompatible<IOperator<Refinement, RealVector>>(draft, path, Broad), "RealVector.GaussianMutator")
            .ShouldBe((Incompatible, ValidationCodes.UnsupportedExecution));
    }

    // Until every type argument of the wrapper is known, the catalog cannot read what it passes on.
    [Fact]
    public void AWrapperWithAnOpenChoiceLeavesTheSlotsBelowOpen()
    {
        var draft = Draft("CountedAlgorithm", ("ChildAlgorithm", new ConfigurationDefinition("GeneticAlgorithm")));

        Decision(Library.FindCompatible<IAlgorithm<RealVector>>(draft, "ChildAlgorithm.Mutator", Broad), "RealVector.GaussianMutator")
            .ShouldBe((Conditional, ConfigurationCodes.ExecutionUnknown));
    }

    // The algorithm around the slot settles the search state.
    [Fact]
    public void AnOperatorForAnotherSearchStateIsExcluded()
    {
        var terminator = nameof(OffspringSelectionTerminator);

        Decision(Consumer.FindCompatible<IAlgorithm<RealVector>>(Draft("GeneticAlgorithm"), "Terminator", Bounded), terminator)
            .Item1.ShouldBe(Incompatible);
        Decision(Consumer.FindCompatible<IAlgorithm<RealVector>>(Draft("OffspringSelectionGeneticAlgorithm"), "Terminator", Bounded), terminator)
            .ShouldBe((Compatible, null));
    }

    // Without an algorithm, only the requirement for a search state stays open.
    [Fact]
    public void AnOperatorAsTheRootIsCheckedAsFarAsTheProblemDecides()
    {
        Decision(Library.FindCompatible(typeof(IOperator<Mutation, RealVector>), Bounded), "RealVector.GaussianMutator").ShouldBe((Compatible, null));
        Decision(Library.FindCompatible(typeof(IOperator<Mutation, RealVector>), Broad), "RealVector.GaussianMutator").Item1.ShouldBe(Incompatible);

        var terminators = Consumer.FindCompatible(typeof(IOperator<Termination, RealVector>), Bounded);
        Decision(terminators, "AfterIterationsTerminator").ShouldBe((Compatible, null));
        Decision(terminators, nameof(OffspringSelectionTerminator)).ShouldBe((Conditional, ConfigurationCodes.ExecutionUnknown));
        Decision(Consumer.FindCompatible(typeof(IOperator<Termination, RealVector>), Broad), nameof(OffspringSelectionTerminator))
            .Item1.ShouldBe(Incompatible);
    }

    // The owners give their mutator another problem, so the problem of the root decides nothing there.
    [Theory]
    [InlineData("Schema.Passing", Incompatible)]
    [InlineData("Schema.Mapping", Conditional)]
    [InlineData("Schema.Overriding", Conditional)]
    public void AnOwnerThatCanChangeTheProblemLeavesItsSlotsOpen(string owner, ConfigurationCompatibility expected)
    {
        Decision(Consumer.FindCompatible<IConfigurationNode>(Draft(owner), "Mutator", Broad), "RealVector.GaussianMutator").Item1.ShouldBe(expected);
    }

    [Fact]
    public void ASlotBelowAReferenceLeavesTheExecutionOpen()
    {
        var pipeline = new ConfigurationDefinition("PipelineMutator", [("ChildOperators", new Value.Sequence([]))]);
        var draft = Draft("SharingAlgorithm", ("ChildAlgorithm", new ConfigurationDefinition("GeneticAlgorithm")), ("Shared", new Value.Sequence([new Value.Reference("shared")])))
            .WithDefinition("shared", new ConfigurationDefinition("GeneticAlgorithm", [("Mutator", pipeline)]));

        Decision(Library.FindCompatible<IAlgorithm<RealVector>>(draft, "ChildAlgorithm.Mutator", Broad), "RealVector.GaussianMutator").Item1.ShouldBe(Incompatible);
        foreach (var path in new[] { "Shared[0].Mutator", "Shared[0].Mutator.ChildOperators[0]" })
            Decision(Library.FindCompatible<IAlgorithm<RealVector>>(draft, path, Broad), "RealVector.GaussianMutator").Item1.ShouldBe(Conditional, path);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnOwnSupportCheckStillNeedsAnInstance(bool bounded)
    {
        Decision(Consumer.FindCompatible<IAlgorithm<RealVector>>(Draft("GeneticAlgorithm"), "Mutator", Problem(bounded)), "Consumer.CustomMutation")
            .ShouldBe((Conditional, ConfigurationCodes.InstanceRequired));
    }

    // Which of its states a run produces depends on how the host runs it.
    [Fact]
    public void AnAlgorithmWithSeveralSearchStatesStaysConditional()
    {
        Decision(Consumer.FindCompatible(typeof(IAlgorithm<RealVector>), Bounded), nameof(TwoStates)).ShouldBe((Conditional, ConfigurationCodes.ExecutionUnknown));
    }

    // As an operator it runs under the search state of the algorithm around it, not under the one that it produces as an algorithm.
    [Fact]
    public void AnAlgorithmThatIsAlsoAnOperatorKeepsTheSearchStateOpen()
    {
        var offspringSelection = new ExecutionSignature(Bounded.SearchSpace, Bounded.Problem, typeof(OffspringSelectionState<RealVector>));
        var terminator = new TerminatingAlgorithm();
        var wrapper = new TerminatedMutator(new GaussianMutator(1, 0.1), new OffspringSelectionTerminator());
        offspringSelection.Supports(terminator).ShouldBeTrue();
        offspringSelection.Supports(wrapper).ShouldBeTrue();

        Decision(Consumer.FindCompatible(typeof(IOperator<Termination, RealVector>), Bounded), nameof(TerminatingAlgorithm))
            .ShouldBe((Conditional, ConfigurationCodes.ExecutionUnknown));
        Decision(Consumer.FindCompatible<IOperator<Mutation, RealVector>>(Draft(nameof(TerminatedMutator)), "Terminator", Bounded), nameof(OffspringSelectionTerminator))
            .ShouldBe((Conditional, ConfigurationCodes.ExecutionUnknown));
        JsonSchemaEvaluator.Accepts(Consumer.ToJsonSchema<IOperator<Termination, RealVector>>(Bounded), ConfigurationJson.Write(Consumer.Export(terminator))).ShouldBeTrue();
        JsonSchemaEvaluator.Accepts(Consumer.ToJsonSchema<IOperator<Mutation, RealVector>>(Bounded), ConfigurationJson.Write(Consumer.Export(wrapper))).ShouldBeTrue();
    }

    // In a slot for its own role, a strategy runs under the search state of the algorithm around it. A base class can be the role.
    [Fact]
    public void AnAlgorithmThatIsAlsoAStrategyKeepsTheSearchStateOpen()
    {
        KeepsTheSearchStateOpen<IStrategy>(nameof(TerminatedStrategy), new TerminatedStrategy(new OffspringSelectionTerminator()));
        KeepsTheSearchStateOpen<AgingScheme>(nameof(TerminatedAgingScheme), new TerminatedAgingScheme(new OffspringSelectionTerminator()));

        static void KeepsTheSearchStateOpen<TRole>(string id, TRole strategy) where TRole : class, IConfigurationNode
        {
            new ExecutionSignature(Bounded.SearchSpace, Bounded.Problem, typeof(OffspringSelectionState<RealVector>)).Supports(strategy).ShouldBeTrue();

            Decision(Consumer.FindCompatible<TRole>(Draft(id), "Terminator", Bounded), nameof(OffspringSelectionTerminator))
                .ShouldBe((Conditional, ConfigurationCodes.ExecutionUnknown), id);
            JsonSchemaEvaluator.Accepts(Consumer.ToJsonSchema<TRole>(Bounded), ConfigurationJson.Write(Consumer.Export(strategy))).ShouldBeTrue(id);
        }
    }

    // A name adds no role, so the algorithm still determines the search state.
    [Fact]
    public void ANamedAlgorithmDeterminesTheSearchState()
    {
        var draft = Draft("NamedAlgorithm", ("ChildAlgorithm", new ConfigurationDefinition("GeneticAlgorithm")), ("Name", "search"));

        Decision(Consumer.FindCompatible<IAlgorithm<RealVector>>(draft, "ChildAlgorithm.Terminator", Bounded), nameof(OffspringSelectionTerminator))
            .Item1.ShouldBe(Incompatible);
        Decision(Consumer.FindCompatible<NamedAlgorithm<RealVector, PopulationState<RealVector>>>(draft, "ChildAlgorithm", Bounded), "OffspringSelectionGeneticAlgorithm")
            .Item1.ShouldBe(Incompatible);
    }

    // An interceptor returns the search state, so even one for ISearchState does not fit an algorithm with a more specific state.
    [Fact]
    public void AnInterceptorDependsOnTheExactSearchState()
    {
        new ExecutionSignature(Bounded.SearchSpace, Bounded.Problem, typeof(PopulationState<RealVector>)).Supports(new IdentityInterceptor<RealVector, ISearchState>()).ShouldBeFalse();

        Decision(Library.FindCompatible(typeof(IdentityInterceptor<RealVector, ISearchState>), Bounded), "IdentityInterceptor")
            .ShouldBe((Conditional, ConfigurationCodes.ExecutionUnknown));
    }

    [Fact]
    public void OnlyAChildSlotAndAClosedRootCanBeQueried()
    {
        Should.Throw<ArgumentException>(() => Library.FindCompatible(typeof(IAlgorithm<>), Bounded));
        Should.Throw<ArgumentException>(() => Library.ToJsonSchema(typeof(IAlgorithm<>), Bounded));
        Should.Throw<ArgumentException>(() => Library.FindCompatible<IAlgorithm<RealVector>>(Draft("GeneticAlgorithm"), "PopulationSize", Bounded))
            .Message.ShouldStartWith("'PopulationSize' is not a child slot.");
    }

    [Fact]
    public void ASchemaOffersEveryAlgorithmThatCanSolveTheProblem()
    {
        var search = GeneticAlgorithm.Create(new UniformDistributedCreator(), new DiscreteCrossover(), new GaussianMutator(1, 0.1), maximumGenerations: 4);
        var genetic = ConfigurationJson.Write(Library.Export(search));
        var evolution = """{"version":1,"root":{"type":"CMAEvolutionStrategy"}}""";
        var population = new ExecutionSignature(Bounded.SearchSpace, Bounded.Problem, typeof(PopulationState<RealVector>));

        var bounded = Library.ToJsonSchema<IAlgorithm<RealVector>>(Bounded);
        JsonSchemaEvaluator.Accepts(bounded, genetic).ShouldBeTrue();
        JsonSchemaEvaluator.Accepts(bounded, evolution).ShouldBeTrue();
        JsonSchemaEvaluator.Accepts(Library.ToJsonSchema<IAlgorithm<RealVector>>(population), evolution).ShouldBeFalse();

        var broad = Library.ToJsonSchema(typeof(IAlgorithm<RealVector>), Broad);
        JsonSchemaEvaluator.Accepts(broad, genetic).ShouldBeFalse();
        JsonSchemaEvaluator.Accepts(broad, evolution).ShouldBeFalse();
    }

    [Fact]
    public void ASchemaChecksTheSlotsOfEachAlgorithmWithItsSearchState()
    {
        var schema = Consumer.ToJsonSchema<IAlgorithm<RealVector>>(Bounded);

        JsonSchemaEvaluator.Accepts(schema, Search("OffspringSelectionGeneticAlgorithm")).ShouldBeTrue();
        JsonSchemaEvaluator.Accepts(schema, Search("GeneticAlgorithm")).ShouldBeFalse();

        static string Search(string algorithm) => ConfigurationJson.Write(Draft(algorithm,
            ("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator")),
            ("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover")),
            ("Mutator", new ConfigurationDefinition("NoChangeMutator")),
            ("Terminator", new ConfigurationDefinition(nameof(OffspringSelectionTerminator)))));
    }

    // Clients compare or cache schemas, so the order of the assemblies must not show.
    [Fact]
    public void EqualCatalogsWriteTheSameSchema()
    {
        var reordered = ConfigurationCatalog.Discover(typeof(ProblemMatchTests).Assembly, typeof(GeneticAlgorithm<>).Assembly);

        reordered.ToJsonSchema<IAlgorithm<RealVector>>(Bounded).ShouldBe(Consumer.ToJsonSchema<IAlgorithm<RealVector>>(Bounded));
    }

    // Each level runs its child with a search state that wraps its own, so listing every state would never end.
    [Fact]
    public void ASearchStateThatGrowsWithEachLevelStaysFiniteAndAcceptsDeepDocuments()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(LayeredAlgorithm<,>).Assembly);
        var root = Enumerable.Range(0, 12).Aggregate(new ConfigurationDefinition("Consumer.LayeredAlgorithm"),
            (inner, _) => new ConfigurationDefinition("Consumer.LayeredAlgorithm", [("Inner", inner)]));
        var document = new ConfigurationDocument(root);
        var population = new ExecutionSignature(Bounded.SearchSpace, Bounded.Problem, typeof(PopulationState<RealVector>));

        population.Supports(catalog.Build<IAlgorithm<RealVector, PopulationState<RealVector>>>(document)).ShouldBeTrue();
        JsonSchemaEvaluator.Accepts(catalog.ToJsonSchema<IAlgorithm<RealVector, PopulationState<RealVector>>>(Bounded), ConfigurationJson.Write(document)).ShouldBeTrue();
        JsonSchemaEvaluator.Accepts(catalog.ToJsonSchema<IAlgorithm<RealVector>>(Bounded), ConfigurationJson.Write(document)).ShouldBeTrue();
    }

    [Fact]
    public void TheSignatureNamesItsTypes()
    {
        Bounded.ToString().ShouldBe("BoundedRealVectorSearchSpace with TestFunctionProblem");
    }

    [Configuration(nameof(OffspringSelectionTerminator))]
    public sealed record OffspringSelectionTerminator : StatelessTerminator<RealVector, BoundedRealVectorSearchSpace, OffspringSelectionState<RealVector>>
    {
        public override bool IsTerminalState(OffspringSelectionState<RealVector> state, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) => false;
    }

    [Configuration(nameof(TerminatingAlgorithm))]
    public sealed record TerminatingAlgorithm : StatelessTerminator<RealVector, BoundedRealVectorSearchSpace, OffspringSelectionState<RealVector>>,
        IAlgorithm<RealVector, PopulationState<RealVector>>
    {
        public override bool IsTerminalState(OffspringSelectionState<RealVector> state, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) => false;

        IAlgorithmExecutor<PopulationState<RealVector>> IAlgorithm<RealVector, PopulationState<RealVector>>.CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<RealVector, TSearchSpace, TProblem, PopulationState<RealVector>> scope) => throw new NotSupportedException();
    }

    [Configuration(nameof(TerminatedMutator))]
    public sealed record TerminatedMutator : WrappingOperator<Mutation, RealVector>, IAlgorithm<RealVector, PopulationState<RealVector>>
    {
        public TerminatedMutator(IOperator<Mutation, RealVector> childOperator, IOperator<Termination, RealVector> terminator)
            : base(childOperator)
        {
            Terminator = terminator;
        }

        public IOperator<Termination, RealVector> Terminator { get; init; }

        public new static IReadOnlyList<IParameter> Parameters { get; } =
        [
            new Parameter<TerminatedMutator, IOperator<Termination, RealVector>>(nameof(Terminator),
                static owner => owner.Terminator, static (owner, value) => owner with { Terminator = value })
        ];

        public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<RealVector, TSearchSpace, TProblem, TSearchState> scope) => throw new NotSupportedException();

        IAlgorithmExecutor<PopulationState<RealVector>> IAlgorithm<RealVector, PopulationState<RealVector>>.CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<RealVector, TSearchSpace, TProblem, PopulationState<RealVector>> scope) => throw new NotSupportedException();
    }

    public interface IStrategy : IConfigurationNode;

    [Configuration(nameof(TerminatedStrategy))]
    public sealed record TerminatedStrategy(IOperator<Termination, RealVector> Terminator) : IStrategy, IAlgorithm<RealVector, PopulationState<RealVector>>
    {
        public static IReadOnlyList<IParameter> Parameters { get; } =
        [
            new Parameter<TerminatedStrategy, IOperator<Termination, RealVector>>(nameof(Terminator),
                static owner => owner.Terminator, static (owner, value) => owner with { Terminator = value })
        ];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;

        IAlgorithmExecutor<PopulationState<RealVector>> IAlgorithm<RealVector, PopulationState<RealVector>>.CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<RealVector, TSearchSpace, TProblem, PopulationState<RealVector>> scope) => throw new NotSupportedException();
    }

    [Configuration(nameof(TerminatedAgingScheme))]
    public sealed record TerminatedAgingScheme(IOperator<Termination, RealVector> Terminator) : AgingScheme, IAlgorithm<RealVector, PopulationState<RealVector>>
    {
        public static IReadOnlyList<IParameter> Parameters { get; } =
        [
            new Parameter<TerminatedAgingScheme, IOperator<Termination, RealVector>>(nameof(Terminator),
                static owner => owner.Terminator, static (owner, value) => owner with { Terminator = value })
        ];

        public override IReadOnlyList<IParameter> GetParameters() => Parameters;

        public override double GetAgeLimit(int layer) => layer + 1;

        IAlgorithmExecutor<PopulationState<RealVector>> IAlgorithm<RealVector, PopulationState<RealVector>>.CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<RealVector, TSearchSpace, TProblem, PopulationState<RealVector>> scope) => throw new NotSupportedException();
    }

    [Configuration(nameof(TwoStates))]
    public sealed record TwoStates : Algorithm<TwoStates, RealVector, PopulationState<RealVector>>, IAlgorithm<RealVector, OffspringSelectionState<RealVector>>
    {
        protected override IAlgorithmExecutor<PopulationState<RealVector>> CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<RealVector, TSearchSpace, TProblem, PopulationState<RealVector>> scope) => throw new NotSupportedException();

        IAlgorithmExecutor<OffspringSelectionState<RealVector>> IAlgorithm<RealVector, OffspringSelectionState<RealVector>>.CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<RealVector, TSearchSpace, TProblem, OffspringSelectionState<RealVector>> scope) => throw new NotSupportedException();
    }
}
