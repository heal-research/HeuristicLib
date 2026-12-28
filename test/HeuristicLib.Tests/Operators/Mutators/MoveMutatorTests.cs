using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators;

public sealed class MoveMutatorTests
{
    [Fact]
    public void ACanceledRun_DrawsNoFurtherNeighbors()
    {
        using var cancellation = new CancellationTokenSource();
        var problem = new TravelingSalesmanProblem(new TravelingSalesmanCoordinatesData([(0, 0), (3, 1), (5, 4), (2, 6)]));
        var executor = ResolutionScope.Create(cancellation.Token)
            .For<Permutation, PermutationSearchSpace, TravelingSalesmanProblem>(problem)
            .Resolve(new SwapMutator());
        var tour = new Permutation(0, 1, 2, 3);
        executor.DrawNeighbors(tour, 5, RandomNumberGenerator.Create(1)).Count.ShouldBe(5);

        cancellation.Cancel();

        Should.Throw<OperationCanceledException>(() => executor.DrawNeighbors(tour, 5, RandomNumberGenerator.Create(1)));
    }
}
