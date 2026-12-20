using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Configuration;

/// <summary>Check whether a live graph can be exported. Each problem is reported at its path from the checked root.</summary>
public sealed class ExportReportTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    [Fact]
    public void ARuntimeTerminatorReportsItsTokenAndItsUnexposedType()
    {
        var algorithm = Algorithm() with { Terminator = new CancellationTokenTerminator<RealVector>(TestContext.Current.CancellationToken) };

        var report = Catalog.CheckExport(algorithm);

        // The token exists only in this process, and the terminator stays out of the shipped catalog.
        Paths(report).ShouldBe<string>(["Terminator.CancellationToken", "Terminator"], ignoreOrder: true);
    }

    [Fact]
    public void AFilteredMutatorIsReportedOncePerDefinitionAtItsFirstEntry()
    {
        var restricted = Catalog.Where((_, type) => type != typeof(GaussianMutator));
        var repeated = new GaussianMutator(1, 0.1);
        // The equal but separate third mutator is a definition of its own.
        var pipeline = new PipelineMutator<RealVector>([repeated, repeated, new GaussianMutator(1, 0.1)]);

        var report = restricted.CheckExport(pipeline);

        Paths(report).ShouldBe<string>(["ChildOperators[0]", "ChildOperators[2]"]);
        Should.Throw<InvalidOperationException>(() => restricted.Export(pipeline)).Message.ShouldStartWith("root.ChildOperators[0]: ");
        Catalog.CheckExport(pipeline).Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void ACounterSharedByTwoOwnersIsNoCycle()
    {
        var calls = new Counter();
        var algorithm = Algorithm() with
        {
            Mutator = new GaussianMutator(1, 0.1).Counted(calls),
            Terminator = new AfterOperatorCountTerminator<RealVector>(calls, 3)
        };

        Catalog.CheckExport(algorithm).Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void AnAlgorithmThatCannotRunCanStillBeSavedForRepair()
    {
        var algorithm = Algorithm() with { PopulationSize = 0 };

        // Run validation rejects the population. Export only asks whether the catalog can represent the graph.
        Paths(algorithm.Validate(new TestFunctionProblem(new SphereFunction(4)))).ShouldContain("PopulationSize");
        Catalog.CheckExport(algorithm).Diagnostics.ShouldBeEmpty();
        Catalog.Build<GeneticAlgorithm<RealVector>>(Catalog.Export(algorithm)).ShouldBe(algorithm);
    }

    [Fact]
    public void ASettingWithoutAConverterIsReportedEvenBelowAnUnexposedOwner()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GaussianMutator).Assembly, typeof(CoolingOffset).Assembly);
        var mutator = new GaussianMutator(1, 0.5) { MutationStrengthAdaptation = new CoolingOffset(new Temperature(300)) };

        // The diagnostic holds the path, so the reason does not repeat it.
        catalog.CheckExport(mutator).Diagnostics.ShouldHaveSingleItem().ShouldBe(
            new ValidationDiagnostic("MutationStrengthAdaptation.Start", $"no portable representation for {typeof(Temperature)}."));
        Paths(catalog.Where((_, type) => type != typeof(CoolingOffset)).CheckExport(mutator))
            .ShouldBe<string>(["MutationStrengthAdaptation", "MutationStrengthAdaptation.Start"], ignoreOrder: true);
        catalog.WithConverter(new KelvinConverter()).CheckExport(mutator).Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void MissingListElementsAreReportedAtTheirIndex()
    {
        var pipeline = new PipelineMutator<RealVector>([new GaussianMutator(1, 0.1), null!]);

        Catalog.CheckExport(pipeline).Diagnostics.Single().Path.ShouldBe("ChildOperators[1]");
        Should.Throw<InvalidOperationException>(() => pipeline.GetParameterValues()).Message.ShouldContain("ChildOperators[1]");
        Should.Throw<InvalidOperationException>(() => Catalog.Export(pipeline)).Message.ShouldContain("root.ChildOperators[1]");
    }

    private static GeneticAlgorithm<RealVector> Algorithm()
    {
        return GeneticAlgorithm.Create(new UniformDistributedCreator(), new DiscreteCrossover(), new GaussianMutator(1, 0.1),
            populationSize: 10, maximumGenerations: 4);
    }

    private static IEnumerable<string> Paths(ValidationReport report) => report.Diagnostics.Select(diagnostic => diagnostic.Path);
}
