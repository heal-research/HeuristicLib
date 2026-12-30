using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.QuadraticAssignment;

namespace HEAL.HeuristicLib.Tests.QuadraticAssignment;

public class QuadraticAssignmentProblemTests
{
    // Swapping the two facilities reverses the directed distances for both flows.
    [Theory]
    [InlineData(new[] { 0, 1 }, 1 * 10 + 2 * 20)]
    [InlineData(new[] { 1, 0 }, 1 * 20 + 2 * 10)]
    public void Evaluate_WeightsDistancesByDirectedFlow(int[] assignment, double expected)
    {
        var flows = new RealMatrix(new double[,] { { 0, 1 }, { 2, 0 } });
        var distances = new RealMatrix(new double[,] { { 0, 10 }, { 20, 0 } });
        var data = new QuadraticAssignmentProblemData(flows, distances);
        var problem = new QuadraticAssignmentProblem(data);

        problem.ProblemData.ShouldBeSameAs(data);
        problem.Evaluate(Permutation.Create(assignment), RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken).ShouldBe((ObjectiveVector)expected);
    }

    // Every product counts as IEEE arithmetic defines it: a zero flow over an infinite distance makes the cost NaN, and
    // a positive flow over it makes the cost infinite.
    [Theory]
    [InlineData(new[] { 0, 1 }, double.NaN)]
    [InlineData(new[] { 1, 0 }, double.PositiveInfinity)]
    public void Evaluate_MultipliesZeroFlowsWithInfiniteDistances(int[] assignment, double expected)
    {
        var flows = new RealMatrix(new double[,] { { 0, 0 }, { 1, 0 } });
        var distances = new RealMatrix(new double[,] { { 0, double.PositiveInfinity }, { 2, 0 } });
        var problem = new QuadraticAssignmentProblem(new QuadraticAssignmentProblemData(flows, distances));

        problem.Evaluate(Permutation.Create(assignment), RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken)[0].ShouldBe(expected);
    }

    // The built-in data and the same matrices behind a consumer implementation add the same products in the same
    // order, so the rounded costs are equal.
    [Theory]
    [InlineData(new[] { 0, 1, 2, 3, 4 })]
    [InlineData(new[] { 3, 0, 4, 1, 2 })]
    public void Evaluate_BuiltInDataRoundsLikeConsumerData(int[] assignment)
    {
        var flows = Matrix(5, (i, j) => (i + 1) / (j + 3.0));
        var distances = Matrix(5, (i, j) => 1 / (1.0 + i + (2 * j)));
        var builtIn = new QuadraticAssignmentProblem(new QuadraticAssignmentProblemData(flows, distances));
        var consumer = new QuadraticAssignmentProblem(new ConsumerData(flows, distances));
        var permutation = Permutation.Create(assignment);

        var expected = consumer.Evaluate(permutation, RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken);

        builtIn.Evaluate(permutation, RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken).ShouldBe(expected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Evaluate_SparseAndDenseBuiltInDataMatchConsumerData(bool sparse)
    {
        const int size = 12;
        var flows = Matrix(size, (i, j) =>
        {
            if (sparse && (i + j) % 5 != 0)
                return 0.0;
            return (i + 1) / (j + 2.0);
        });
        var distances = Matrix(size, (i, j) => i == j ? 0.0 : 1.0 / (1.0 + i + (3 * j)));
        var builtIn = new QuadraticAssignmentProblem(new QuadraticAssignmentProblemData(flows, distances));
        var consumer = new QuadraticAssignmentProblem(new ConsumerData(flows, distances));
        var permutation = Permutation.CreateRandom(size, RandomNumberGenerator.Create(42));

        var expected = consumer.Evaluate(permutation, RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken);

        builtIn.Evaluate(permutation, RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken).ShouldBe(expected);
    }

    private static RealMatrix Matrix(int size, Func<int, int, double> element)
    {
        var elements = new double[size, size];
        for (var i = 0; i < size; i++)
        {
            for (var j = 0; j < size; j++)
                elements[i, j] = element(i, j);
        }

        return new RealMatrix(elements);
    }

    private sealed class ConsumerData(RealMatrix flows, RealMatrix distances) : IQuadraticAssignmentProblemData
    {
        public int Size => flows.Rows;
        public double GetFlow(int facilityA, int facilityB) => flows[facilityA, facilityB];
        public double GetDistance(int locationA, int locationB) => distances[locationA, locationB];
    }
}
