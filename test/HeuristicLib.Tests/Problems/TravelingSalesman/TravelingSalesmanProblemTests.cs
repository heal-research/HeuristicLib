using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.TravelingSalesman;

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

    // The built-in matrix and the same matrix behind a consumer implementation add the same distances in the same order,
    // so the rounded lengths are equal.
    [Theory]
    [InlineData(new[] { 0, 1, 2, 3, 4 })]
    [InlineData(new[] { 3, 0, 4, 1, 2 })]
    public void Evaluate_BuiltInMatrixRoundsLikeConsumerData(int[] tour)
    {
        var elements = new double[5, 5];
        for (var i = 0; i < 5; i++)
        {
            for (var j = 0; j < 5; j++)
                elements[i, j] = 1 / (1.0 + i + (2 * j));
        }

        var distances = new RealMatrix(elements);
        var builtIn = new TravelingSalesmanProblem(new TravelingSalesmanDistanceMatrixProblemData(distances));
        var consumer = new TravelingSalesmanProblem(new ConsumerData(distances));
        var permutation = Permutation.Create(tour);

        var expected = consumer.Evaluate(permutation, DummyRandomNumberGenerator.Instance, TestContext.Current.CancellationToken);

        builtIn.Evaluate(permutation, DummyRandomNumberGenerator.Instance, TestContext.Current.CancellationToken).ShouldBe(expected);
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

    [Fact]
    public void Evaluate_RejectsTourExceedingDistanceMatrixDimensions()
    {
        var distances = new RealMatrix(new double[,] { { 0, 1 }, { 1, 0 } });
        var problem = new TravelingSalesmanProblem(new TravelingSalesmanDistanceMatrixProblemData(distances));

        Should.Throw<ArgumentOutOfRangeException>(() =>
            problem.Evaluate(Permutation.Create(0, 1, 2), DummyRandomNumberGenerator.Instance, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Evaluate_HonorsDerivedCoordinatesDataCustomGetDistance()
    {
        var coordinates = new double[,] { { 0, 0 }, { 3, 4 } };
        var problem = new TravelingSalesmanProblem(new ConstantTollCoordinatesData(coordinates, edgeCost: 7.0));

        var score = problem.Evaluate(
            Permutation.Create(0, 1), DummyRandomNumberGenerator.Instance, TestContext.Current.CancellationToken);

        score[0].ShouldBe(14.0);
    }

    [Fact]
    public void Evaluate_BuiltInCoordinatesMatchesSummedGetDistanceForEveryMeasure()
    {
        var coordinates = new double[,]
        {
            { 10.25, 20.5 }, { 42.1, 13.7 }, { -5.3, 88.9 }, { 19.4, -31.2 }, { 73.6, 51.8 }
        };
        var tour = Permutation.Create(2, 0, 4, 1, 3);

        foreach (var measure in Enum.GetValues<DistanceMeasure>())
        {
            var data = new TravelingSalesmanCoordinatesData(coordinates, measure);
            var problem = new TravelingSalesmanProblem(data);
            if (measure == DistanceMeasure.Direct)
            {
                Should.Throw<ArgumentException>(() =>
                    problem.Evaluate(tour, DummyRandomNumberGenerator.Instance, TestContext.Current.CancellationToken));
                continue;
            }

            var expected = 0.0;
            for (var i = 0; i < tour.Count - 1; i++)
                expected += data.GetDistance(tour[i], tour[i + 1]);
            expected += data.GetDistance(tour[^1], tour[0]);

            var actual = problem.Evaluate(tour, DummyRandomNumberGenerator.Instance, TestContext.Current.CancellationToken);

            actual[0].ShouldBe(expected);
        }
    }

    private sealed class ConsumerData(RealMatrix distances) : ITravelingSalesmanProblemData
    {
        public int NumberOfCities => distances.Rows;
        public double GetDistance(int fromCity, int toCity) => distances[fromCity, toCity];
    }

    private sealed class ConstantTollCoordinatesData(double[,] coordinates, double edgeCost)
        : TravelingSalesmanCoordinatesData(coordinates), ITravelingSalesmanProblemData
    {
        double ITravelingSalesmanProblemData.GetDistance(int fromCity, int toCity) => fromCity == toCity ? 0.0 : edgeCost;
    }
}
