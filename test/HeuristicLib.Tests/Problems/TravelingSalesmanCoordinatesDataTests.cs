using HEAL.HeuristicLib.Problems.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Problems;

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

    [Fact]
    public void GetDistance_ShouldUseConfiguredDistanceMeasure()
    {
        var data = new TravelingSalesmanCoordinatesData(
          [(0.0, 0.0), (1.0, 1.0)],
          DistanceMeasure.UpperEuclidean);

        var result = data.GetDistance(0, 1);

        result.ShouldBe(2.0);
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
