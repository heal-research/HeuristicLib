using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class DocumentWorkflowTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static ConfigurationDefinition Algorithm => new("GeneticAlgorithm",
    [
        ("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator")),
        ("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover")),
        ("Mutator", new ConfigurationDefinition("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", 0.1)])),
        ("PopulationSize", 10), ("MaximumGenerations", 4)
    ]);

    [Fact]
    public void SharingTargetsTheSameMutationAfterRoundTripAndEdit()
    {
        var first = Catalog.Build<GeneticAlgorithm<RealVector>>(new ConfigurationDocument(Algorithm));
        var second = first with { PopulationSize = 12 };
        var cycle = CycleAlgorithm.Create(first, second).Sharing(first.Mutator);

        var saved = ConfigurationJson.Write(Catalog.Export(cycle));
        var edited = ConfigurationJson.Read(saved)
            .WithParameterValue("ChildAlgorithm.Algorithms[1].Mutator.MutationStrength", 0.4);
        var loaded = Catalog.Build<IAlgorithm<RealVector>>(edited)
            .ShouldBeOfType<SharingAlgorithm<RealVector, PopulationState<RealVector>>>();

        var shared = loaded.Shared.Single().ShouldBeOfType<GaussianMutator>();
        shared.MutationStrength.ShouldBe(0.4);
        loaded.GetParameterValue("ChildAlgorithm.Algorithms[0].Mutator").ShouldBeSameAs(shared);
        loaded.GetParameterValue("ChildAlgorithm.Algorithms[1].Mutator").ShouldBeSameAs(shared);
        first.Mutator.ShouldBeOfType<GaussianMutator>().MutationStrength.ShouldBe(0.1);
    }

    [Fact]
    public void HostCanExcludeAChildWithoutChangingTheOriginalCatalog()
    {
        var restricted = Catalog.Where((_, type) => type != typeof(GaussianMutator));
        var draft = new ConfigurationDocument(Algorithm);

        Should.Throw<InvalidOperationException>(() => restricted.Build<GeneticAlgorithm<RealVector>>(draft))
            .Message.ShouldContain("Mutator");
        var algorithm = Catalog.Build<GeneticAlgorithm<RealVector>>(draft);
        Should.Throw<InvalidOperationException>(() => restricted.Export(algorithm)).Message.ShouldContain("Mutator");
    }

    [Fact]
    public void OmittedSelectorCannotBypassHostSelection()
    {
        var restricted = Catalog.Where((_, type) => type != typeof(TournamentSelector<>));
        var draft = new ConfigurationDocument(Algorithm);
        Should.Throw<InvalidOperationException>(() => restricted.Build<GeneticAlgorithm<RealVector>>(draft))
            .Message.ShouldContain("Selector");
    }

    [Fact]
    public void ADeclaredRuntimeDependencyIsReportedAtItsPath()
    {
        var algorithm = Catalog.Build<GeneticAlgorithm<RealVector>>(new ConfigurationDocument(Algorithm));
        var runtime = algorithm with { Terminator = new CancellationTokenTerminator<RealVector>(TestContext.Current.CancellationToken) };

        Should.Throw<InvalidOperationException>(() => Catalog.Export(runtime))
            .Message.ShouldContain("Terminator.CancellationToken");
    }

    // One position and a fraction of one have different effects despite the same numeric magnitude.
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 4)]
    public void PositionAlternativeSurvivesTransferToTheTypedOperator(bool fraction, int changedPositions)
    {
        Value positions = fraction ? new Value.Real(1.0) : new Value.Integer(1);
        var draft = new ConfigurationDocument(new ConfigurationDefinition("RealVector.GaussianMutator",
        [
            ("Positions", positions), ("MutationStrength", 0.1)
        ]));
        var loaded = ConfigurationJson.Read(ConfigurationJson.Write(draft));
        var mutator = Catalog.Build<GaussianMutator>(loaded);

        RealVector original = [0, 0, 0, 0];
        var result = GaussianMutator.Mutate(original, RandomNumberGenerator.Create(42),
            [-1], [1], mutator.Positions, mutator.MutationStrength);
        result.Count(x => x != 0).ShouldBe(changedPositions);
    }

    [Theory]
    [InlineData("Calls", 1)]
    [InlineData("Iterations", 4)]
    public void TheObservationSettingSelectsWhatIsCounted(string observation, int expected)
    {
        var document = new ConfigurationDocument(new ConfigurationDefinition("CountedAlgorithm",
        [
            ("Observation", observation),
            ("ChildAlgorithm", Algorithm),
            ("Counter", new ConfigurationDefinition("Counter"))
        ]));
        var loaded = ConfigurationJson.Read(ConfigurationJson.Write(document));
        var ga = Catalog.Build<IAlgorithm<RealVector>>(loaded)
            .ShouldBeAssignableTo<IAlgorithm<RealVector, PopulationState<RealVector>>>();
        Catalog.Export(ga).GetParameterValue("Observation").ShouldBe(new Value.Text(observation));
        var counter = ga.GetParameterValue("Counter").ShouldBeOfType<Counter>();
        var problem = new TestFunctionProblem(new SphereFunction(4));
        var run = ga.CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        run.Result(counter).CurrentCount.ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void OnlyTheLinkedTerminatorSeesMutationCalls(bool shared, int expectedCount)
    {
        var document = new ConfigurationDocument(Algorithm,
            [("calls", new ConfigurationDefinition("Counter")), ("other", new ConfigurationDefinition("Counter"))])
            .WithParameterValue("MaximumGenerations", 8)
            .WithParameterValue("MutationRate", 1.0)
            .WithParameterValue("Mutator", new ConfigurationDefinition("Counted",
            [
                ("ChildOperator", Algorithm.Parameters["Mutator"]),
                ("Counter", new Value.Reference("calls"))
            ]))
            .WithParameterValue("Terminator", new ConfigurationDefinition("AfterOperatorCountTerminator",
            [
                ("Counter", new Value.Reference(shared ? "calls" : "other")),
                ("MaximumCount", 3)
            ]));

        var loaded = ConfigurationJson.Read(ConfigurationJson.Write(document));
        var ga = Catalog.Build<GeneticAlgorithm<RealVector>>(loaded);
        var calls = ga.GetParameterValue("Mutator.Counter").ShouldBeOfType<Counter>();
        var stop = ga.GetParameterValue("Terminator.Counter").ShouldBeOfType<Counter>();
        var problem = new TestFunctionProblem(new SphereFunction(4));
        var run = ga.CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        run.Result(stop).CurrentCount.ShouldBe(expectedCount);
        if (!shared)
            run.Result(calls).CurrentCount.ShouldBeGreaterThan(3);
    }
}
