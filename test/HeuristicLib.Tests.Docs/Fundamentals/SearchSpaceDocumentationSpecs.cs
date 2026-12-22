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
    public void ABoundIsBroadcastOrGivenPerPosition()
    {
        #region real-vector-space
        var space = new BoundedRealVectorSearchSpace(
            length: 4,
            minimum: [-5.12],
            maximum: [5.12]);
        #endregion real-vector-space

        #region mixed-bounds-space
        var mixedSpace = new BoundedRealVectorSearchSpace(
            length: 3,
            minimum: [0.0, -10.0, 1.0],
            maximum: [1.0, 10.0, 100.0]);
        #endregion mixed-bounds-space

        space.Contains([5.12, -5.12, 0, 0]).ShouldBeTrue();
        space.Contains([5.13, -5.12, 0, 0]).ShouldBeFalse();
        mixedSpace.Contains([0.5, -10, 100]).ShouldBeTrue();
        mixedSpace.Contains([1.5, -10, 100]).ShouldBeFalse();
        Should.Throw<ArgumentException>(() => new BoundedRealVectorSearchSpace(2, double.NaN, 1.0));
        Should.Throw<ArgumentException>(() => new BoundedRealVectorSearchSpace(2, 2.0, 1.0));
    }

    [Fact]
    public async Task OperatorsReadTheSearchSpaceOfTheRun()
    {
        #region operators-without-a-space
        var creator = new UniformDistributedCreator();
        var mutator = new GaussianMutator(
            positions: 0.2,
            mutationStrength: 0.15);
        #endregion operators-without-a-space

        var space = new BoundedRealVectorSearchSpace(length: 4, minimum: 2.0, maximum: 3.0);
        var problem = FuncProblem.Create((RealVector candidate) => candidate.Sum(), space, SingleObjective.Minimize);
        var algorithm = HillClimber.Create(creator, mutator);

        var state = await algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);

        space.Contains(state.EvaluatedCandidate.Candidate).ShouldBeTrue();
    }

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
