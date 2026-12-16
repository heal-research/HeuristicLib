using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Problems;

public class TravelingSalesmanDistanceMatrixProblemDataTests
{
    // The matrix must be square and contain at least one city.
    [Theory]
    [InlineData(0, 0, "at least one city")]
    [InlineData(1, 2, "must be square")]
    [InlineData(2, 1, "must be square")]
    public void Constructor_RejectsInvalidDimensions(int rows, int columns, string reason)
    {
        var error = Should.Throw<ArgumentException>(() => new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[rows, columns])));

        error.ParamName.ShouldBe("distances");
        error.Message.ShouldContain(reason);
    }

    [Fact]
    public void Constructor_AcceptsOneCity()
    {
        new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[1, 1])).NumberOfCities.ShouldBe(1);
    }

    [Fact]
    public void Distances_AndGetDistanceReadTheDirectedMatrix()
    {
        var distances = new RealMatrix(new double[,] { { 0, 7 }, { 9, 0 } });

        var data = new TravelingSalesmanDistanceMatrixProblemData(distances);

        data.NumberOfCities.ShouldBe(2);
        data.Distances.ShouldBe(distances);
        data.GetDistance(0, 1).ShouldBe(7.0);
        data.GetDistance(1, 0).ShouldBe(9.0);
    }

    [Fact]
    public void Equality_ComparesDistanceMatrices()
    {
        var a = new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[,] { { 0, 7 }, { 9, 0 } }));
        var same = new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[,] { { 0, 7 }, { 9, 0 } }));
        var different = new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[,] { { 0, 8 }, { 9, 0 } }));

        a.ShouldBe(same);
        a.GetHashCode().ShouldBe(same.GetHashCode());
        a.ShouldNotBe(different);
    }
}
