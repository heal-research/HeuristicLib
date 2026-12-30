using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.TravelingSalesman;

public class TravelingSalesmanCoordinatesDataTests
{
    [Fact]
    public void TupleConstructor_ShouldThrow_WhenEmpty()
    {
        var ex = Should.Throw<ArgumentException>(() =>
          new TravelingSalesmanCoordinatesData([]));

        ex.Message.ShouldContain("at least one city");
    }

    // A coordinate matrix must have exactly two columns.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void MatrixConstructor_RejectsWrongColumnCount(int columns)
    {
        Should.Throw<ArgumentException>(() => new TravelingSalesmanCoordinatesData(new double[1, columns]))
            .Message.ShouldContain("two columns");
    }

    [Fact]
    public void MatrixConstructor_ShouldThrow_WhenThereAreNoCities()
    {
        var coordinates = new double[0, 2];

        var ex = Should.Throw<ArgumentException>(() =>
          new TravelingSalesmanCoordinatesData(coordinates));

        ex.Message.ShouldContain("at least one city");
    }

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
    public void GetDistance_Geo_MatchesTheTsplibReference()
    {
        // TSPLIB ulysses16 cities 1 and 2 in DDD.MM format (Reinelt 1995, TSPLIB 95, § 2.4).
        CheckDistance(DistanceMeasure.Geo, 38.24, 20.42, 39.57, 26.15, 509);
    }

    [Fact]
    public void GetDistance_RejectsTheDirectMeasure()
    {
        var data = new TravelingSalesmanCoordinatesData([(0.0, 0.0), (1.0, 1.0)], DistanceMeasure.Direct);

        Should.Throw<ArgumentException>(() => data.GetDistance(0, 1)).Message.ShouldContain("requires distance matrix");
    }

    private static void CheckDistance(DistanceMeasure measure, double x1, double y1, double x2, double y2, double expected)
    {
        var data = new TravelingSalesmanCoordinatesData([(x1, y1), (x2, y2)], measure);

        data.GetDistance(0, 1).ShouldBe(expected, 1e-12);
        data.GetDistance(1, 0).ShouldBe(expected, 1e-12);
    }

    // TSPLIB GEO gives (int)(6378.388 * acos(1) + 1) = 1 for identical coordinates (Reinelt 1995, TSPLIB 95,
    // Universität Heidelberg, § 2.4); a matrix built from coordinates has a zero diagonal.
    [Fact]
    public void GetDistance_Geo_ShouldBeZero_FromACityToItself()
    {
        var data = new TravelingSalesmanCoordinatesData([(10.0, 20.0), (30.0, 40.0)], DistanceMeasure.Geo);

        data.GetDistance(1, 1).ShouldBe(0.0);
    }

    [Fact]
    public void GetDistance_Geo_ShouldKeepTsplibDistance_BetweenDistinctCitiesAtTheSameCoordinates()
    {
        var data = new TravelingSalesmanCoordinatesData([(10.0, 20.0), (10.0, 20.0)], DistanceMeasure.Geo);

        data.GetDistance(0, 1).ShouldBe(1.0);
    }

    [Fact]
    public void TupleConstructor_ShouldCloneCoordinates()
    {
        var coordinates = new[] {
      (0.0, 0.0),
      (3.0, 4.0)
    };

        var data = new TravelingSalesmanCoordinatesData(coordinates);

        coordinates[1] = (100.0, 100.0);

        data.NumberOfCities.ShouldBe(2);
        data.GetDistance(0, 1).ShouldBe(5.0, 1e-10);
    }

    [Fact]
    public void MatrixConstructor_ShouldCloneCoordinates()
    {
        double[,] coordinates = { { 0, 0 }, { 3, 4 }, { 6, 8 } };

        var data = new TravelingSalesmanCoordinatesData(coordinates);
        coordinates[1, 0] = 100;
        coordinates[1, 1] = 100;

        data.NumberOfCities.ShouldBe(3);
        data.GetDistance(0, 1).ShouldBe(5.0, 1e-10);
    }
}
