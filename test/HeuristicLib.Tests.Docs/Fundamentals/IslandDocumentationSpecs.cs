#region island-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
#endregion island-imports

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public class IslandDocumentationSpecs
{
    [Fact]
    public async Task IslandsExchangeTheirBestCandidates()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region island-run
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 10));

        var algorithm = IslandGeneticAlgorithm.Create(
            creator: new UniformDistributedCreator(),
            crossover: new SinglePointCrossover(),
            mutator: new GaussianMutator(positions: 0.1, mutationStrength: 0.5),
            numberOfIslands: 5,
            islandSize: 50,
            migrationInterval: 20,
            migrants: 0.1,
            maximumGenerations: 200);
        #endregion island-run

        #region island-observe
        var overall = algorithm.Iterations.TracePopulationQuality();
        var bestOfEachIsland = algorithm.Iterations.Trace(observation => observation.State.Islands
            .Select(island => island.EvaluatedCandidates.Min(member => member.ObjectiveVector[0]))
            .ToValueArray());

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [overall, bestOfEachIsland], cancellationToken: cancellationToken);
        var state = await run.CompleteAsync();

        foreach (var generation in (int[])[0, 19, 20, 199])
        {
            var islands = run.Result(bestOfEachIsland).Snapshot()[generation].Value;
            Console.WriteLine($"Generation {generation}: {string.Join("  ", islands.Select(best => best.ToString("F2")))}");
        }

        Console.WriteLine($"Best score: {run.Result(overall).Snapshot()[^1].Value.Best[0]:F2}");
        #endregion island-observe

        // The page states that an island is at least as good as its source was before the migration in generation 20.
        var trace = run.Result(bestOfEachIsland).Snapshot();
        state.Islands.Count.ShouldBe(5);
        state.Population.EvaluatedCandidates.Count.ShouldBe(250);
        for (var island = 0; island < 5; island++)
            trace[20].Value[island].ShouldBeLessThanOrEqualTo(trace[19].Value[(island + 4) % 5]);
    }
}
