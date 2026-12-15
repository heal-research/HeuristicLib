#region composite-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
#endregion composite-imports

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public class SearchSpaceDocumentationSpecs
{
    [Fact]
    public async Task ACompositeSearchSpaceCombinesAnOrderWithSpeeds()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region composite-problem
        double[] work = [4, 2, 8, 1, 5];
        var searchSpace = new CompositeSearchSpace<Permutation, PermutationSearchSpace, RealVector, BoundedRealVectorSearchSpace>(
            new PermutationSearchSpace(work.Length),
            new BoundedRealVectorSearchSpace(work.Length, minimum: 0.5, maximum: 4.0));

        var cost = (CompositeCandidate<Permutation, RealVector> schedule) =>
        {
            var (order, speeds) = schedule;
            var time = 0.0;
            var total = 0.0;
            foreach (var job in order)
            {
                time += work[job] / speeds[job];
                total += time + speeds[job] * speeds[job];
            }

            return total;
        };

        var problem = FuncProblem.Create(cost, searchSpace, SingleObjective.Minimize);
        #endregion composite-problem

        #region composite-algorithm
        var algorithm = GeneticAlgorithm.Create(
            creator: searchSpace.CombineCreators(new RandomPermutationCreator(), new UniformDistributedCreator()),
            crossover: searchSpace.CombineCrossovers(new OrderCrossover(), new UniformArithmeticCrossover()),
            mutator: searchSpace.CombineMutators(new SwapMutator(), new GaussianMutator(positions: 0.4, mutationStrength: 0.1)),
            mutationRate: 0.5,
            maximumGenerations: 200);

        var state = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);
        #endregion composite-algorithm

        // A job that n jobs wait for, itself included, costs n * work / speed + speed², at best 3 * (n * work / 2)^(2/3).
        // The sum is smallest when the shortest job goes first.
        var optimum = work.Order().Select((amount, position) => 3 * Math.Pow((work.Length - position) * amount / 2, 2.0 / 3)).Sum();
        state.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]).ShouldBeInRange(optimum - 1e-9, optimum * 1.01);
        state.Population.Candidates.ShouldAllBe(candidate => searchSpace.Contains(candidate));
    }
}
