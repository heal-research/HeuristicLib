#region cma-es-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
#endregion cma-es-imports
using System.Text.Json.Nodes;

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

#pragma warning disable S101
public class CMAEvolutionStrategyDocumentationSpecs
#pragma warning restore S101
{
    [Fact]
    public async Task CmaEsSolvesAProblemWithDependentVariables()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region cma-es-problem
        var problem = FuncProblem.Create(
            (RealVector x) => Math.Pow(x[0] + x[1] - 3, 2) + Math.Pow(1000 * (x[0] - x[1] + 1), 2),
            new BoundedRealVectorSearchSpace(length: 2, minimum: -5, maximum: 5),
            SingleObjective.Minimize);
        #endregion cma-es-problem

        #region cma-es-run
        var algorithm = new CMAEvolutionStrategy();

        var state = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);

        RealVector solution = state.Distribution.GetMeanCandidate(problem.SearchSpace);
        CMAStopReason? reason = state.StopReason;
        #endregion cma-es-run

        // The page states these results.
        solution.ShouldBe([1.0, 2.0], 1e-6);
        reason.ShouldBe(CMAStopReason.Converged);
        state.Distribution.Generation.ShouldBeLessThan(300);

        var samples = new JsonArray();
        await foreach (var sample in algorithm.RunStreaming(problem, RandomNumberGenerator.Create(seed: 42),
            cancellationToken: TestContext.Current.CancellationToken))
        {
            if (sample.Distribution.Generation is 1 or 10 or 25 or 50 or 80)
            {
                var population = sample.Population.EvaluatedCandidates;
                population.Count.ShouldBe(6);
                samples.Add(new JsonObject
                {
                    ["generation"] = sample.Distribution.Generation,
                    ["x"] = FigureData.Numbers(population.Select(item => item.Candidate[0])),
                    ["y"] = FigureData.Numbers(population.Select(item => item.Candidate[1]))
                });
            }
        }
        samples.Count.ShouldBe(5);
        FigureData.Write("cma-es", new JsonObject { ["samples"] = samples });

        #region cma-es-start
        var fromKnownVector = algorithm with
        {
            Creator = new NormalDistributedCreator(new RealVector(0.5, 1.5), 0.0),
            InitialStepSizes = 0.2
        };
        #endregion cma-es-start

        var refined = await fromKnownVector.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);
        refined.Distribution.GetMeanCandidate(problem.SearchSpace).ShouldBe([1.0, 2.0], 1e-6);
    }
}
