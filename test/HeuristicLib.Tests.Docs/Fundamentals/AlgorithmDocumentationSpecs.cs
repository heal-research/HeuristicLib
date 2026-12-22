using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public sealed class AlgorithmDocumentationSpecs
{
    private readonly TravelingSalesmanProblem travelingSalesmanProblem = new(
        new TravelingSalesmanCoordinatesData([(0, 0), (0, 3), (4, 3), (4, 0), (2, 5)]));

    [Fact]
    public void AProblemRecommendsOperatorsAndTheSearchSpaceFillsTheRest()
    {
        #region recommended-operators
        var algorithm = GeneticAlgorithm.For(
            travelingSalesmanProblem,
            populationSize: 100,
            maximumGenerations: 500);
        #endregion recommended-operators

        algorithm.Creator.ShouldBeOfType<RandomPermutationCreator>();
        algorithm.Crossover.ShouldBeOfType<OrderCrossover>();
        algorithm.Mutator.ShouldBeOfType<InversionMutator>();
        EvolutionStrategy.For(travelingSalesmanProblem).Crossover.ShouldBeNull();
        GeneticAlgorithm.For(travelingSalesmanProblem.SearchSpace).Crossover.ShouldBeOfType<EdgeRecombinationCrossover>();
    }

    [Fact]
    public async Task ASettingIsOverriddenAndTheAlgorithmRuns()
    {
        #region override-operator
        var algorithm = GeneticAlgorithm.For(travelingSalesmanProblem) with
        {
            Crossover = new EdgeRecombinationCrossover()
        };
        #endregion override-operator

        algorithm.Crossover.ShouldBeOfType<EdgeRecombinationCrossover>();
        algorithm = algorithm with { PopulationSize = 10, MaximumGenerations = 5 };
        var problem = travelingSalesmanProblem;
        var random = RandomNumberGenerator.Create(seed: 1);

#pragma warning disable xUnit1051 // The displayed code has no cancellation token.
        #region run-algorithm
        var finalState = await algorithm.RunToCompletionAsync(problem, random);
        #endregion run-algorithm

        #region stream-algorithm
        await foreach (var state in algorithm.RunStreaming(problem, random))
        {
            Console.WriteLine(state.Population.EvaluatedCandidates.Count);
        }
        #endregion stream-algorithm
#pragma warning restore xUnit1051

        finalState.Population.EvaluatedCandidates.Count.ShouldBe(10);
        PrintedOutput.Lines().ShouldBe(["10", "10", "10", "10", "10"]);
    }
}
