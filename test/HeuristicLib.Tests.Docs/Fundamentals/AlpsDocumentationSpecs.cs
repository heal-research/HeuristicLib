#region alps-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
#endregion alps-imports

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public class AlpsDocumentationSpecs
{
    [Fact]
    public async Task AgeLayersKeepNewCandidatesApartFromOldOnes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region alps-run
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 10));

        var algorithm = AlpsGeneticAlgorithm.Create(
            creator: new UniformDistributedCreator(),
            crossover: new SinglePointCrossover(),
            mutator: new GaussianMutator(positions: 0.1, mutationStrength: 0.5),
            layerSize: 50,
            numberOfLayers: 5,
            ageGap: 10,
            maximumGenerations: 200);

        var state = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);

        var best = state.Population.EvaluatedCandidates
            .MinBy(member => member.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;
        #endregion alps-run

        #region alps-layers
        foreach (var layer in state.Layers)
        {
            var ages = layer.EvaluatedCandidates.Select(member => state.GetAge(member.Candidate)).ToArray();
            Console.WriteLine($"{ages.Length} candidates, up to {ages.DefaultIfEmpty().Max()} generations old");
        }
        #endregion alps-layers

        // The page states the age limits of the five layers and that the best candidate is in the last one.
        double[] ageLimits = [10, 20, 40, 90, double.PositiveInfinity];
        state.Layers.Count.ShouldBe(5);
        foreach (var (index, layer) in state.Layers.Index())
            layer.EvaluatedCandidates.Select(member => state.GetAge(member.Candidate)).ShouldAllBe(age => age <= ageLimits[index]);
        state.Layers[^1].EvaluatedCandidates.ShouldContain(member => member.ObjectiveVector[0] <= best.ObjectiveVector[0]);
    }
}
