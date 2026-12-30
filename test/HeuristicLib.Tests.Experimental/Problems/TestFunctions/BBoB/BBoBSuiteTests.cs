using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions.BBoB;

namespace HEAL.HeuristicLib.Tests.TestFunctions.BBoB;

// BBoBReferenceTests in the scenario suite compares the values with COCO's.
public class BBoBSuiteTests
{
    public static TheoryData<int> FunctionNumbers => new(Enumerable.Range(1, 24));

    [Theory]
    [MemberData(nameof(FunctionNumbers))]
    public void Evaluate_WithNaNCoordinate_ReturnsNaN(int function)
    {
        BBoBSuite.GetProblem(function, 3, 1).Evaluate(new RealVector(0.0, double.NaN, 0.0)).ShouldBe(double.NaN);
    }

    [Theory]
    [MemberData(nameof(FunctionNumbers))]
    public void Evaluate_WithInfiniteCoordinates_ReturnsPositiveInfinity(int function)
    {
        var solution = new RealVector(double.PositiveInfinity, double.NegativeInfinity, 1.0);

        BBoBSuite.GetProblem(function, 3, 1).Evaluate(solution).ShouldBe(double.PositiveInfinity);
    }

    // The asymmetry of these functions overflows for large finite coordinates. COCO returns +inf at these points.
    [Theory]
    [InlineData(12, 1e5, 0.0, -1e5)]
    [InlineData(15, -1e5, 1e5, 1e5)]
    [InlineData(17, -5e4, -5e4, 5e4)]
    [InlineData(18, -5e4, -5e4, 5e4)]
    public void Evaluate_WhenATransformationOverflows_ReturnsPositiveInfinity(int function, double x1, double x2, double x3)
    {
        BBoBSuite.GetProblem(function, 3, 1).Evaluate(new RealVector(x1, x2, x3)).ShouldBe(double.PositiveInfinity);
    }

    [Fact]
    public void GetProblem_EqualsOnlyTheSameFunctionDimensionAndInstance()
    {
        var problem = BBoBSuite.GetProblem(1, 2, 1);

        BBoBSuite.GetProblem(1, 2, 1).ShouldBe(problem);
        BBoBSuite.GetProblem(2, 2, 1).ShouldNotBe(problem);
        BBoBSuite.GetProblem(1, 3, 1).ShouldNotBe(problem);
        BBoBSuite.GetProblem(1, 2, 2).ShouldNotBe(problem);
    }

    // function: 1 to 24; dimension: at least 2
    [Theory]
    [InlineData(0, 2)]
    [InlineData(25, 2)]
    [InlineData(1, 1)]
    public void GetProblem_OutsideTheSuite_Throws(int function, int dimension)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => BBoBSuite.GetProblem(function, dimension, 1));
    }

    [Theory]
    [MemberData(nameof(FunctionNumbers))]
    public void Evaluate_WithWrongLengthVector_ThrowsArgumentException(int function)
    {
        var problem = BBoBSuite.GetProblem(function, 3, 1);

        Should.Throw<ArgumentException>(() => problem.Evaluate(new RealVector(0.5)));
        Should.Throw<ArgumentException>(() => problem.Evaluate(new RealVector(0.5, -0.5)));
        Should.Throw<ArgumentException>(() => problem.Evaluate(new RealVector(0.5, -0.5, 0.25, 0.1)));
    }

    [Fact]
    public void FSchaffersRaw_MatchesExactPowArithmetic()
    {
        double[] input = [3.304, 0.0];
        var tmp = (input[0] * input[0]) + (input[1] * input[1]);
        var expected = Math.Pow(Math.Pow(tmp, 0.25) * (1.0 + Math.Pow(Math.Sin(50.0 * Math.Pow(tmp, 0.1)), 2.0)), 2.0);

        Functions.FSchaffersRaw(input).ShouldBe(expected);
    }
}
