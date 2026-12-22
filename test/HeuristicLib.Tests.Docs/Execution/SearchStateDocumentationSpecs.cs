using System.Globalization;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.Docs.Execution;

public sealed class SearchStateDocumentationSpecs
{
    [Fact]
    public async Task APopulationStateIsReportedEveryTenGenerations()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region population-states
        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new UniformArithmeticCrossover { Alpha = 0.7 },
            new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            populationSize: 100,
            maximumGenerations: 50,
            mutationRate: 0.2);

        var random = RandomNumberGenerator.Create(seed: 7);
        var generation = 0;

        await foreach (var state in algorithm.RunStreaming(problem, random))
        {
            generation++;
            if (generation % 10 != 0)
            {
                continue;
            }

            var best = state.Population.EvaluatedCandidates
                .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;

            Console.WriteLine($"Generation {generation,2}: {best.ObjectiveVector[0]:F4}");
        }
        #endregion population-states
#pragma warning restore xUnit1051

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "Generation 10: 3.1857",
            "Generation 20: 3.1857",
            "Generation 30: 3.1857",
            "Generation 40: 2.2827",
            "Generation 50: 1.4610"
        ]);
    }

    [Fact]
    public async Task ASingleSolutionStateHoldsTheCurrentCandidate()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var algorithm = HillClimber.Create(
            new UniformDistributedCreator(),
            new GaussianMutator(positions: 1.0, mutationStrength: 0.15));
        var random = RandomNumberGenerator.Create(seed: 1);
        var scores = new List<double>();

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region single-solution-states
        await foreach (var state in algorithm.RunStreaming(problem, random))
        {
            var current = state.EvaluatedCandidate;
            Console.WriteLine($"{current.ObjectiveVector[0]:F4}");
        }
        #endregion single-solution-states

        await foreach (var state in algorithm.RunStreaming(problem, random))
        {
            scores.Add(state.EvaluatedCandidate.ObjectiveVector[0]);
            state.Population.EvaluatedCandidates.ShouldBe([state.EvaluatedCandidate]);
        }
#pragma warning restore xUnit1051

        scores.ShouldBeInOrder(SortDirection.Descending);
        PrintedOutput.Lines().Length.ShouldBe(scores.Count);
    }
}
