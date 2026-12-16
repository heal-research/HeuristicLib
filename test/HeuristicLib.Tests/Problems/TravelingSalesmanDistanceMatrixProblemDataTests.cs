using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Problems;

public class TravelingSalesmanDistanceMatrixProblemDataTests
{
    [Fact]
    public void Constructor_ShouldSetNumberOfCities()
    {
        var distances = new RealMatrix(new double[,]
        {
            { 0, 1 },
            { 1, 0 }
        });

        var data = new TravelingSalesmanDistanceMatrixProblemData(distances);

        data.NumberOfCities.ShouldBe(2);
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenMatrixIsNotSquare()
    {
        var distances = new RealMatrix(new double[,]
        {
            { 0, 1, 2 },
            { 3, 4, 5 }
        });

        var ex = Should.Throw<ArgumentException>(() =>
            new TravelingSalesmanDistanceMatrixProblemData(distances));

        ex.Message.ShouldContain("must be square");
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenThereAreNoCities()
    {
        var distances = new RealMatrix(new double[0, 0]);

        var ex = Should.Throw<ArgumentException>(() =>
            new TravelingSalesmanDistanceMatrixProblemData(distances));

        ex.Message.ShouldContain("at least one city");
    }

    [Fact]
    public void GetDistance_ShouldReturnMatrixEntry()
    {
        var distances = new RealMatrix(new double[,]
        {
            { 0, 7 },
            { 9, 0 }
        });

        var data = new TravelingSalesmanDistanceMatrixProblemData(distances);

        data.GetDistance(0, 1).ShouldBe(7.0);
        data.GetDistance(1, 0).ShouldBe(9.0);
    }

    [Fact]
    public void Equality_ComparesDistanceMatrices()
    {
        var a = new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[,]
        {
            { 0, 7 },
            { 9, 0 }
        }));
        var same = new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[,]
        {
            { 0, 7 },
            { 9, 0 }
        }));
        var different = new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[,]
        {
            { 0, 8 },
            { 9, 0 }
        }));

        a.ShouldBe(same);
        a.GetHashCode().ShouldBe(same.GetHashCode());
        a.ShouldNotBe(different);
    }
}
