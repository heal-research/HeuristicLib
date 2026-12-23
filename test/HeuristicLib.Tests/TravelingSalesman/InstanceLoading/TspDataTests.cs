using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.TravelingSalesman.InstanceLoading;

public class TspDataTests
{
    [Fact]
    public void GetDistanceMatrix_ReturnsTheProvidedDistances()
    {
        double[,] distances = { { 0, 1 }, { 1, 0 } };
        var data = new TspData { Dimension = 2, DistanceMeasure = DistanceMeasure.Direct, Distances = distances };

        data.GetDistanceMatrix().ShouldBeSameAs(distances);
    }

    [Fact]
    public void GetDistanceMatrix_MeasuresEveryPairOfCoordinates()
    {
        var data = new TspData { Dimension = 3, DistanceMeasure = DistanceMeasure.Euclidean, Coordinates = new double[,] { { 0, 0 }, { 3, 4 }, { 6, 8 } } };

        data.GetDistanceMatrix().ShouldBe(new double[,] { { 0, 5, 10 }, { 5, 0, 5 }, { 10, 5, 0 } });
    }

    // TSPLIB GEO gives one for distinct cities at the same coordinates, but the diagonal stays zero.
    [Fact]
    public void GetDistanceMatrix_KeepsAZeroDiagonalForGeo()
    {
        var data = new TspData { Dimension = 2, DistanceMeasure = DistanceMeasure.Geo, Coordinates = new double[,] { { 10, 20 }, { 10, 20 } } };

        data.GetDistanceMatrix().ShouldBe(new double[,] { { 0, 1 }, { 1, 0 } });
    }

    [Fact]
    public void GetDistanceMatrix_RejectsTheDirectMeasureWithoutDistances()
    {
        var data = new TspData { Dimension = 2, DistanceMeasure = DistanceMeasure.Direct, Coordinates = new double[2, 2] };

        Should.Throw<InvalidOperationException>(data.GetDistanceMatrix).Message.ShouldContain("requires a distance matrix");
    }

    // Each city needs one row and one column of distances, and there is at least one city.
    [Theory]
    [InlineData(2, 2, 3)]
    [InlineData(3, 2, 3)]
    [InlineData(1, 2, 2)]
    [InlineData(3, 2, 2)]
    [InlineData(0, 0, 0)]
    public void GetDistanceMatrix_RejectsDistancesThatDoNotMatchTheDimension(int dimension, int rows, int columns)
    {
        var data = new TspData { Dimension = dimension, DistanceMeasure = DistanceMeasure.Direct, Distances = new double[rows, columns] };

        Should.Throw<InvalidOperationException>(data.GetDistanceMatrix).Message.ShouldContain($"{dimension} cities");
        Should.Throw<InvalidOperationException>(data.ToDistanceMatrixData);
    }

    // Each city needs one row of coordinates.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Conversions_RejectCoordinatesThatDoNotMatchTheDimension(int dimension)
    {
        var data = new TspData { Dimension = dimension, DistanceMeasure = DistanceMeasure.Euclidean, Coordinates = new double[2, 2] };

        Should.Throw<InvalidOperationException>(data.ToCoordinatesData).Message.ShouldContain($"{dimension} cities");
        Should.Throw<InvalidOperationException>(data.GetDistanceMatrix).Message.ShouldContain($"{dimension} cities");
    }

    [Fact]
    public void Conversions_RejectMissingCoordinates()
    {
        var data = new TspData { Dimension = 2, DistanceMeasure = DistanceMeasure.Euclidean };

        Should.Throw<InvalidOperationException>(data.ToCoordinatesData).Message.ShouldContain("no coordinates");
        Should.Throw<InvalidOperationException>(data.GetDistanceMatrix).Message.ShouldContain("no coordinates");
    }

    // Coordinates have exactly two columns and at least one row.
    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    [InlineData(1, 3)]
    public void Conversions_RejectCoordinatesOfAnotherShape(int rows, int columns)
    {
        var data = new TspData { Dimension = rows, DistanceMeasure = DistanceMeasure.Euclidean, Coordinates = new double[rows, columns] };

        Should.Throw<InvalidOperationException>(data.ToCoordinatesData).Message.ShouldContain("two columns");
        Should.Throw<InvalidOperationException>(data.GetDistanceMatrix).Message.ShouldContain("two columns");
    }
}
