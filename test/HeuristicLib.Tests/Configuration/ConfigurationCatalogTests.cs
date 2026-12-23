using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Discover opted-in types, export live configurations and build them back from documents.
public sealed class ConfigurationCatalogTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly ConfigurationDocument Draft = new(new ConfigurationDefinition("GeneticAlgorithm",
    [
        ("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator")),
        ("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover")),
        ("Mutator", new ConfigurationDefinition("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", 0.1)])),
        ("Terminator", new ConfigurationDefinition("AfterOperatorCountTerminator",
        [
            ("Counter", new ConfigurationDefinition("Counter")), ("MaximumCount", 3)
        ]))
    ]));

    [Fact]
    public void ExportedAlgorithmRebuildsWithItsDefaultsAndSharedCounter()
    {
        var document = RoundTrip(Catalog, Configure(new Counter()));

        // Export states the defaults the configuration took instead of relying on the library's current ones.
        string TypeAt(string path) => document.GetParameterValue(path).ShouldBeOfType<ConfigurationDefinition>().Type;
        document.GetParameterValue("Elites").ShouldBe(new Value.Integer(GeneticAlgorithmDefaults.Elites));
        Catalog.Types[TypeAt("Selector")].ShouldBe(typeof(TournamentSelector<>));
        Catalog.Types[TypeAt("Evaluator")].ShouldBe(typeof(ProblemEvaluator<>));

        var ga = Catalog.Build<IAlgorithm<RealVector, PopulationState<RealVector>>>(document).ShouldBeOfType<GeneticAlgorithm<RealVector>>();
        var counter = ga.Mutator.ShouldBeOfType<CountedOperator<Mutation, RealVector>>().Counter.ShouldBeOfType<Counter>();
        ga.Terminator.ShouldBeOfType<AfterOperatorCountTerminator<RealVector>>().Counter.ShouldBeSameAs(counter);
        ga.ShouldBe(Configure(counter));

        var run = ga.CreateRun(new TestFunctionProblem(new SphereFunction(4)), RandomNumberGenerator.Create(42),
            cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();
        // One mutation call per generation reaches the shared maximum before the generation limit.
        run.Result(counter).CurrentCount.ShouldBe(3);
    }

    // One member and the whole population differ only in the kind of the stored number.
    [Fact]
    public void CountsAndSharesOfThePopulationStayDistinctInADocument()
    {
        var counts = Configure(new Counter()) with { Mutator = new GaussianMutator(1, 0.1), Terminator = null, Elites = 1, Selector = new TournamentSelector<RealVector>(1) };
        var shares = counts with { Elites = 1.0, Selector = new TournamentSelector<RealVector>(1.0) };

        foreach (var path in new[] { "Elites", "Selector.TournamentSize" })
        {
            RoundTrip(Catalog, counts).GetParameterValue(path).ShouldBe(new Value.Integer(1));
            RoundTrip(Catalog, shares).GetParameterValue(path).ShouldBe(new Value.Real(1.0));
        }
        Catalog.Build<GeneticAlgorithm<RealVector>>(RoundTrip(Catalog, counts)).ShouldBe(counts);
        Catalog.Build<GeneticAlgorithm<RealVector>>(RoundTrip(Catalog, shares)).ShouldBe(shares);
    }

    [Fact]
    public void ConsumerConfigurationOptsInDirectlyFromASelectedAssembly()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GaussianMutator).Assembly, typeof(ConsumerOffset).Assembly);
        var mutator = new GaussianMutator(1, 0.5) { MutationStrengthAdaptation = new ConsumerOffset(0.25) };

        var document = RoundTrip(catalog, mutator);

        document.GetParameterValue("MutationStrengthAdaptation.Offset").ShouldBe(new Value.Real(0.25));
        catalog.Build<IOperator<Mutation, RealVector>>(document).ShouldBe(mutator);
        // A catalog without the consumer's assembly does not know its configuration.
        Should.Throw<InvalidOperationException>(() => Catalog.Build<IOperator<Mutation, RealVector>>(document))
            .Message.ShouldContain("MutationStrengthAdaptation");
        // A derived type inherits the declared parameters but not the opt-in.
        catalog.Types.Values.ShouldNotContain(typeof(DerivedOffset));
        Should.Throw<InvalidOperationException>(() => catalog.Export(mutator with { MutationStrengthAdaptation = new DerivedOffset(0.25) }))
            .Message.ShouldContain("MutationStrengthAdaptation");
    }

    // Each row breaks one slot of a draft that builds. The diagnostic names that slot by its path from the root.
    [Theory]
    [InlineData(Defect.Missing, "Crossover")] // required member
    [InlineData(Defect.Missing, "Mutator.Positions")] // constructor argument without a default
    [InlineData(Defect.UnknownSetting, "Mutator.Strength")]
    [InlineData(Defect.UnknownType, "Selector")]
    [InlineData(Defect.OtherCase, "Terminator.Counter")]
    public void BuildNamesTheInvalidSlotByItsPath(Defect defect, string path)
    {
        Catalog.Build<IAlgorithm<RealVector, PopulationState<RealVector>>>(Draft).ShouldBeOfType<GeneticAlgorithm<RealVector>>();
        var invalid = defect switch
        {
            Defect.Missing => Draft.WithoutParameterValue(path),
            Defect.UnknownSetting => Draft.WithParameterValue(path, 0.1),
            Defect.UnknownType => Draft.WithParameterValue(path, new ConfigurationDefinition("RouletteSelector")),
            _ => Draft.WithParameterValue(path,
                new ConfigurationDefinition(Draft.GetParameterValue(path).ShouldBeOfType<ConfigurationDefinition>().Type.ToLowerInvariant()))
        };

        Should.Throw<InvalidOperationException>(() => Catalog.Build<IAlgorithm<RealVector, PopulationState<RealVector>>>(invalid))
            .Message.ShouldContain(path);
    }

    [Fact]
    public void RebuiltPipelineSharesOnlyItsRepeatedChild()
    {
        var repeated = new GaussianMutator(1, 0.1);
        var pipeline = new PipelineMutator<RealVector>([repeated, repeated, new GaussianMutator(1, 0.1)]);

        var children = Catalog.Build<PipelineMutator<RealVector>>(RoundTrip(Catalog, pipeline)).ChildOperators;

        children.ShouldBe(pipeline.ChildOperators);
        children[1].ShouldBeSameAs(children[0]);
        children[2].ShouldNotBeSameAs(children[0]);
    }

    public enum Defect
    {
        Missing,
        UnknownSetting,
        UnknownType,
        OtherCase
    }

    private static ConfigurationDocument RoundTrip(ConfigurationCatalog catalog, IConfigurationNode root)
    {
        return ConfigurationJson.Read(ConfigurationJson.Write(catalog.Export(root)));
    }

    [Theory]
    [InlineData(typeof(string))]
    [InlineData(typeof(IAlgorithm<>))]
    public void RuntimeContractsMustBeClosedConfigurationTypes(Type rootType)
    {
        Should.Throw<ArgumentException>(() => Catalog.CheckBuild(Draft, rootType)).ParamName.ShouldBe("rootType");
        Should.Throw<ArgumentException>(() => Catalog.Build(Draft, rootType)).ParamName.ShouldBe("rootType");
        Should.Throw<ArgumentException>(() => Catalog.FindCompatible(Draft, "Mutator", rootType)).ParamName.ShouldBe("rootType");
    }

    private static GeneticAlgorithm<RealVector> Configure(Counter calls)
    {
        return GeneticAlgorithm.Create(new UniformDistributedCreator(), new DiscreteCrossover(), new GaussianMutator(1.0, 0.2).Counted(calls),
            terminator: new AfterOperatorCountTerminator<RealVector>(calls, 3), populationSize: 20, maximumGenerations: 8, mutationRate: 1.0);
    }
}

// A consumer's adaptation that opts in directly. Its setting reaches the constructor.
[Configuration("Consumer.FixedOffset")]
public record ConsumerOffset : IConfigurationNode<IAdaptation>
{
    public ConsumerOffset(double offset)
    {
        Offset = offset;
    }

    public double Offset { get; init; }

    public static Parameter<ConsumerOffset, double> OffsetParameter { get; } =
        new(nameof(Offset), static node => node.Offset, static (node, value) => node with { Offset = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [OffsetParameter];

    public virtual IReadOnlyList<IParameter> GetParameters() => Parameters;

    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = Offset };
}

// Inherits the declared parameters without its own opt-in.
public sealed record DerivedOffset : ConsumerOffset
{
    public DerivedOffset(double offset)
        : base(offset)
    {
    }
}
