using HEAL.HeuristicLib.Problems.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Problems;

public class DistanceHelperTests
{
    // Fractional differences distinguish rounding rules. Either axis can determine Maximum and Chebyshev.
    [Theory]
    [InlineData(DistanceMeasure.Euclidean, 1, 1, 1.4142135623730951)]
    [InlineData(DistanceMeasure.RoundedEuclidean, 1, 1, 1)]
    [InlineData(DistanceMeasure.UpperEuclidean, 1, 1, 2)]
    [InlineData(DistanceMeasure.Manhattan, 3.25, 4.25, 8)]
    [InlineData(DistanceMeasure.Maximum, 4.5, 3, 5)]
    [InlineData(DistanceMeasure.Maximum, 3, 4.5, 5)]
    [InlineData(DistanceMeasure.Chebyshev, 4.5, 3, 4.5)]
    [InlineData(DistanceMeasure.Chebyshev, 3, 4.5, 4.5)]
    [InlineData(DistanceMeasure.Att, 2, 3, 2)]
    public void GetDistance_AppliesTheRequestedMeasure(DistanceMeasure measure, double dx, double dy, double expected)
    {
        DistanceHelper.GetDistance(measure, 1, 2, 1 - dx, 2 + dy).ShouldBe(expected, 1e-12);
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
        var result = DistanceHelper.GetDistance(DistanceMeasure.RoundedEuclidean, 0, 0, distance, 0);

        result.ShouldBe(expected);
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
    public void GetDistance_Geo_ShouldBeSymmetric()
    {
        var d1 = DistanceHelper.GetDistance(DistanceMeasure.Geo, 10.0, 20.0, 30.0, 40.0);
        var d2 = DistanceHelper.GetDistance(DistanceMeasure.Geo, 30.0, 40.0, 10.0, 20.0);

        d2.ShouldBe(d1);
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

        result[0, 0].ShouldBe(0.0);
        result[1, 1].ShouldBe(0.0);
        result[2, 2].ShouldBe(0.0);

        result[0, 1].ShouldBe(5.0, 1e-10);
        result[1, 0].ShouldBe(5.0, 1e-10);

        result[0, 2].ShouldBe(10.0, 1e-10);
        result[2, 0].ShouldBe(10.0, 1e-10);

        result[1, 2].ShouldBe(5.0, 1e-10);
        result[2, 1].ShouldBe(5.0, 1e-10);
    }

    // At 2.5 the rounded distance uses TSPLIB nint. At sqrt(2) the ceiling differs from nint.
    [Theory]
    [InlineData(DistanceMeasure.RoundedEuclidean, 2.5, 0, 3)]
    [InlineData(DistanceMeasure.UpperEuclidean, 1, 1, 2)]
    public void GetDistanceMatrix_UsesRequestedMeasureInBothDirections(DistanceMeasure measure, double x, double y, double expected)
    {
        double[,] coordinates = { { 0, 0 }, { x, y } };

        var result = DistanceHelper.GetDistanceMatrix(measure, coordinates, distances: null, dimension: 2);

        result[0, 1].ShouldBe(expected);
        result[1, 0].ShouldBe(expected);
    }
}
