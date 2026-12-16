using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Problems;

public class TravelingSalesmanProblemTests
{
    // The asymmetric matrix distinguishes the two directions and includes a nonzero closing edge.
    [Theory]
    [InlineData(new[] { 0, 1, 2 }, 2 + 6 + 15)]
    [InlineData(new[] { 1, 0, 2 }, 1 + 9 + 7)]
    public void Evaluate_SumsDirectedEdgesIncludingTheReturnToTheFirstCity(int[] tour, double expected)
    {
        var distances = new RealMatrix(new double[,] { { 0, 2, 9 }, { 1, 0, 6 }, { 15, 7, 0 } });
        var data = new TravelingSalesmanDistanceMatrixProblemData(distances);
        var problem = new TravelingSalesmanProblem(data);

        problem.ProblemData.ShouldBeSameAs(data);
        problem.Evaluate(Permutation.Create(tour), DummyRandomNumberGenerator.Instance, TestContext.Current.CancellationToken).ShouldBe((ObjectiveVector)expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultProblem_TraversesTheFourByFourGrid(bool useFactory)
    {
        var problem = useFactory ? TravelingSalesmanProblem.CreateDefault() : new TravelingSalesmanProblem();
        // A serpentine tour has fifteen unit edges and closes across three more grid intervals.
        Permutation tour = [0, 1, 2, 3, 7, 6, 5, 4, 8, 9, 10, 11, 15, 14, 13, 12];

        problem.ProblemData.NumberOfCities.ShouldBe(16);
        problem.Evaluate(tour, DummyRandomNumberGenerator.Instance, TestContext.Current.CancellationToken)[0].ShouldBe(1800.0);
    }
}
