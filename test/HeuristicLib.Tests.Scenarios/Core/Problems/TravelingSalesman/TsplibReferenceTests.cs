using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Problems.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Scenarios.Core.Problems.TravelingSalesman;

// Reference values of Reinelt (1991), TSPLIB: A Traveling Salesman Problem Library, ORSA Journal on Computing 3(4).
public class TsplibReferenceTests
{
    // berlin52.opt.tour from TSPLIB, 1-based.
    private static readonly int[] Berlin52OptimalTour =
    [
        1, 49, 32, 45, 19, 41, 8, 9, 10, 43, 33, 51, 11, 52, 14, 13, 47, 26, 27, 28, 12, 25, 4, 6, 15, 5,
        24, 48, 38, 37, 40, 39, 36, 35, 34, 44, 46, 16, 29, 50, 20, 23, 30, 2, 7, 42, 21, 17, 3, 18, 31, 22
    ];

    private const double Berlin52Optimum = 7542;

    [Fact]
    public void Berlin52_ShouldLoadAsRoundedEuclideanInstance()
    {
        var data = TsplibTspInstanceProvider.LoadData(Path.Combine("TestData", "berlin52.tsp"));

        data.Name.ShouldBe("berlin52");
        data.Dimension.ShouldBe(52);
        data.DistanceMeasure.ShouldBe(DistanceMeasure.RoundedEuclidean);
    }

    [Fact]
    public void Berlin52_OptimalTour_ShouldHaveTheKnownOptimalLength_FromCoordinates()
    {
        var data = TsplibTspInstanceProvider.LoadData(Path.Combine("TestData", "berlin52.tsp"));
        var problem = new TravelingSalesmanProblem(data.ToCoordinatesData());

        var length = problem.Evaluate(OptimalTour(), RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken);

        length[0].ShouldBe(Berlin52Optimum);
    }

    [Fact]
    public void Berlin52_OptimalTour_ShouldHaveTheKnownOptimalLength_FromDistanceMatrix()
    {
        var data = TsplibTspInstanceProvider.LoadData(Path.Combine("TestData", "berlin52.tsp"));
        var problem = new TravelingSalesmanProblem(data.ToDistanceMatrixData());

        var length = problem.Evaluate(OptimalTour(), RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken);

        length[0].ShouldBe(Berlin52Optimum);
    }

    private static Permutation OptimalTour() => new(Berlin52OptimalTour.Select(city => city - 1));
}
