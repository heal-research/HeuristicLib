using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Decoding;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Docs.Reference;

public class CandidateModelDocumentationSpecs
{
    [Fact]
    public async Task ADecodedProblemIsSearchedThroughGenotypes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region decoded-problem
        var problem = TravelingSalesmanProblem.CreateDefault();
        var keys = problem.DecodedBy(RandomKeys.Instance);

        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new UniformArithmeticCrossover(),
            new GaussianMutator(positions: 0.2, mutationStrength: 0.1),
            maximumGenerations: 100);

        var state = await algorithm.RunToCompletionAsync(keys, RandomNumberGenerator.Create(seed: 1), cancellationToken: cancellationToken);
        var best = state.Population.EvaluatedCandidates
            .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;

        Permutation tour = keys.Decode(best.Candidate);
        #endregion decoded-problem

        problem.Evaluate(tour, RandomNumberGenerator.Create(seed: 0), cancellationToken).ShouldBe(best.ObjectiveVector);
    }

    [Fact]
    public void ADecodingEvaluatorCachesDecodedCandidates()
    {
        var evaluations = 0;
        var problem = FuncProblem.Create(
            (Permutation order) =>
            {
                Interlocked.Increment(ref evaluations);
                return (double)order[0];
            },
            new PermutationSearchSpace(3),
            SingleObjective.Minimize);
        var keys = problem.DecodedBy(RandomKeys.Instance);
        var algorithm = GeneticAlgorithm.Create(new UniformDistributedCreator(), new UniformArithmeticCrossover(), new GaussianMutator(0.2, 0.1), maximumGenerations: 5);

        #region decoding-evaluator
        var cached = algorithm with
        {
            Evaluator = DecodingEvaluator.For(keys, new ProblemEvaluator<Permutation>().Cached())
        };
        #endregion decoding-evaluator

        cached.RunToCompletion(keys, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);

        // The page states that each permutation is evaluated once, and there are six of length 3.
        evaluations.ShouldBeLessThanOrEqualTo(6);
    }
}
