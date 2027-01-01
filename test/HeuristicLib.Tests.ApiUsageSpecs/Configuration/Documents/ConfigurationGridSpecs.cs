using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using Dimension = HEAL.HeuristicLib.Configuration.ConfigurationGridDimension;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Configuration;

public sealed class ConfigurationGridSpecs
{
    [Fact]
    public void WriteAnExperimentInOneProgramAndRunItInAnother()
    {
        var geneticAlgorithm = new ConfigurationDefinition("GeneticAlgorithm",
        [
            ("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator")),
            ("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover")),
            ("Mutator", new ConfigurationDefinition("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", 0.1)])),
            ("PopulationSize", 10),
            ("MaximumGenerations", 5)
        ]);
        var tournament = new ConfigurationGrid(new ConfigurationDefinition("TournamentSelector"),
            [[("TournamentSize", new Dimension.List([new(2), new(3)]))]]);
        var proportional = new ConfigurationGrid(new ConfigurationDefinition("ProportionalSelector"));
        var grid = new ConfigurationGrid(geneticAlgorithm,
        [[
            ("Selector", new Dimension.List([tournament, proportional])),
            ("Mutator.MutationStrength", new Dimension.Geometric(0.01, 1.0, 10))
        ]]);

        var json = ConfigurationGridJson.Write(new ConfigurationGridDocument([grid]) { Repetitions = 2, Seed = 42 });

        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var document = ConfigurationGridJson.Read(json);
        var candidates = catalog.BuildGrid<IAlgorithm<RealVector, PopulationState<RealVector>>>(document);
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        candidates.CheckRun(problem).ThrowIfInvalid();
        var grids = candidates.Select(candidate => candidate.Configuration.AsParameterGrid()).ToArray();
        var experiment = Experiment.Create(grids, document.Repetitions);
        var results = experiment.RunToCompletion(problem, RandomNumberGenerator.Create(document.Seed ?? 0),
            cancellationToken: TestContext.Current.CancellationToken);

        candidates.Length.ShouldBe(9);
        results.Length.ShouldBe(18);
        candidates[^1].Settings.ShouldBe(
            [("Mutator.MutationStrength", 1.0), ("Selector", new ConfigurationDefinition("ProportionalSelector"))]);
    }
}
