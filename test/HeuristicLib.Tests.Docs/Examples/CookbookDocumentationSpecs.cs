#region cookbook-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
#endregion cookbook-imports

namespace HEAL.HeuristicLib.Tests.Docs.Examples;

public sealed class CookbookDocumentationSpecs
{
    [Fact]
    public async Task APausedRunContinuesItsTrace()
    {
        #region cookbook-setup
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new UniformArithmeticCrossover { Alpha = 0.7 },
            new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            populationSize: 100,
            maximumGenerations: 100,
            mutationRate: 0.2);
        #endregion cookbook-setup

        var random = RandomNumberGenerator.Create(seed: 42);
        var cancellationToken = TestContext.Current.CancellationToken;

        #region cookbook-pause
        var quality = algorithm.Iterations.TracePopulationQuality();
        var run = algorithm.CreateRun(problem, random, [quality], cancellationToken: cancellationToken);
        var trace = run.Result(quality);

        await foreach (var _ in run.Stream())
        {
            if (trace.SampleCount == 2)
            {
                break;
            }
        }

        Console.WriteLine($"Paused after {trace.SampleCount} samples");

        var final = await run.CompleteAsync();

        Console.WriteLine($"Finished with {trace.SampleCount} samples and {final.Population.EvaluatedCandidates.Count} candidates");
        #endregion cookbook-pause

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe(["Paused after 2 samples", "Finished with 100 samples and 100 candidates"]);
    }
}
