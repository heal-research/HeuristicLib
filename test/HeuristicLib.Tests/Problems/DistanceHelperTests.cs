using HEAL.HeuristicLib.Problems.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Problems;

public class DistanceHelperTests
{
    // Fractional differences distinguish rounding rules (including even midpoints such as 4.5 and 6.5).
    // Either axis can determine Maximum and Chebyshev.
    [Theory]
    [InlineData(DistanceMeasure.Euclidean, 1, 1, 1.4142135623730951)]
    [InlineData(DistanceMeasure.RoundedEuclidean, 1, 1, 1)]
    [InlineData(DistanceMeasure.UpperEuclidean, 1, 1, 2)]
    [InlineData(DistanceMeasure.Manhattan, 2.25, 4.25, 7)]
    [InlineData(DistanceMeasure.Maximum, 4.5, 3, 5)]
    [InlineData(DistanceMeasure.Maximum, 3, 4.5, 5)]
    [InlineData(DistanceMeasure.Chebyshev, 4.5, 3, 4.5)]
    [InlineData(DistanceMeasure.Chebyshev, 3, 4.5, 4.5)]
    [InlineData(DistanceMeasure.Att, 2, 3, 2)]
    public void CoordinateDistances_ApplyTheRequestedMeasure(DistanceMeasure measure, double dx, double dy, double expected)
    {
        CheckDistance(measure, 1, 2, 1 - dx, 2 + dy, expected);
    }

    // The pair and matrix APIs dispatch each measure independently.
    private static void CheckDistance(DistanceMeasure measure, double x1, double y1, double x2, double y2, double expected)
    {
        double[,] coordinates = { { x1, y1 }, { x2, y2 } };
        var matrix = DistanceHelper.GetDistanceMatrix(measure, coordinates, distances: null, dimension: 2);

        DistanceHelper.GetDistance(measure, x1, y1, x2, y2).ShouldBe(expected, 1e-12);
        matrix[0, 1].ShouldBe(expected, 1e-12);
        matrix[1, 0].ShouldBe(expected, 1e-12);
        matrix[0, 0].ShouldBe(0);
        matrix[1, 1].ShouldBe(0);
    }

    // TSPLIB EUC_2D defines the distance as nint(sqrt(xd * xd + yd * yd)) with nint(x) = (int)(x + 0.5), so a distance
    // exactly halfway between two integers rounds up (Reinelt 1995, TSPLIB 95, Universität Heidelberg, § 2.1).
    // distance: down to k for k <= d < k + 0.5; up to k + 1 for k + 0.5 <= d < k + 1. An even k tells nint from
    // rounding half to even.
    public static TheoryData<double, double> HalfwayDistances => new()
    {
        { Math.BitDecrement(2.5), 2.0 },
        { 2.5, 3.0 },
        { Math.BitIncrement(2.5), 3.0 }
    };

    [Theory]
    [MemberData(nameof(HalfwayDistances))]
    public void GetDistance_RoundedEuclidean_ShouldRoundHalfDistancesUp_AsTsplibNint(double distance, double expected)
    {
        CheckDistance(DistanceMeasure.RoundedEuclidean, 0, 0, distance, 0, expected);
    }

    [Fact]
    public void GetDistance_Direct_ShouldThrowArgumentException()
    {
        var ex = Should.Throw<ArgumentException>(() =>
          DistanceHelper.GetDistance(DistanceMeasure.Direct, 0, 0, 1, 1));

        ex.Message.ShouldContain("requires distance matrix");
    }

    [Fact]
    public void GetDistance_Geo_ShouldReturnOne_ForEqualCoordinates()
    {
        var result = DistanceHelper.GetDistance(DistanceMeasure.Geo, 10, 20, 10, 20);

        result.ShouldBe(1.0);
    }

    [Fact]
    public void GetDistance_Geo_MatchesTsplibReferenceAndIsSymmetric()
    {
        // TSPLIB ulysses16 cities 1 and 2 in DDD.MM format (Reinelt 1995, TSPLIB 95, § 2.4).
        CheckDistance(DistanceMeasure.Geo, 38.24, 20.42, 39.57, 26.15, 509);
        DistanceHelper.GetDistance(DistanceMeasure.Geo, 39.57, 26.15, 38.24, 20.42).ShouldBe(509);
    }

    [Fact]
    public void GetDistanceMatrix_ShouldReturnProvidedDistancesInstance_WhenDistancesIsNotNull()
    {
        var distances = new double[,] {
      { 0, 1 },
      { 1, 0 }
    };

        var result = DistanceHelper.GetDistanceMatrix(
          DistanceMeasure.Direct,
          coordinates: null,
          distances: distances,
          dimension: 2);

        result.ShouldBeSameAs(distances);
    }

    [Fact]
    public void GetDistanceMatrix_ShouldThrow_WhenDirectMeasureHasNoDistanceMatrix()
    {
        var ex = Should.Throw<ArgumentException>(() =>
          DistanceHelper.GetDistanceMatrix(
            DistanceMeasure.Direct,
            coordinates: null,
            distances: null,
            dimension: 2));

        ex.ParamName.ShouldBe("distances");
        ex.Message.ShouldContain("requires a distance matrix");
    }

    [Fact]
    public void GetDistanceMatrix_ShouldThrow_WhenCoordinatesAndDistancesAreMissing()
    {
        var ex = Should.Throw<ArgumentNullException>(() =>
          DistanceHelper.GetDistanceMatrix(
            DistanceMeasure.Euclidean,
            coordinates: null,
            distances: null,
            dimension: 2));

        ex.ParamName.ShouldBe("coordinates");
        ex.Message.ShouldContain("Neither distances nor coordinates are provided");
    }

    // Each city needs one row of coordinates.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void GetDistanceMatrix_ShouldThrow_WhenTheCoordinatesDoNotMatchTheDimension(int dimension)
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            DistanceHelper.GetDistanceMatrix(DistanceMeasure.Euclidean, new double[2, 2], distances: null, dimension));
    }

    [Fact]
    public void GetDistanceMatrix_ShouldBuildSymmetricEuclideanMatrix_FromCoordinates()
    {
        var coordinates = new double[,] {
      { 0, 0 },
      { 3, 4 },
      { 6, 8 }
    };

        var result = DistanceHelper.GetDistanceMatrix(
          DistanceMeasure.Euclidean,
          coordinates: coordinates,
          distances: null,
          dimension: 3);

        result.ShouldBe(new double[,] { { 0, 5, 10 }, { 5, 0, 5 }, { 10, 5, 0 } });
    }
}
