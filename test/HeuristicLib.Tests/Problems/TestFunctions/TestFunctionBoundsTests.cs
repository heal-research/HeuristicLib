using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions;

public class TestFunctionBoundsTests
{
    [Fact]
    public void TestFunctionProblem_UsesPerVariableBoundsOfAWrappedFunction()
    {
        var function = new BoundedFunction([0, -5], [1, 5]).Shifted([1, 1]);

        var searchSpace = new TestFunctionProblem(function).SearchSpace;

        searchSpace.ShouldBe(new BoundedRealVectorSearchSpace(2, [0, -5], [1, 5]));
    }

    // Bounds of length 1 and length Dimension: both scalar, each side scalar, and neither scalar. In the last case each
    // function supplies the tighter bound of one variable.
    [Theory]
    [InlineData(new[] { -3.0 }, new[] { 3.0 }, new[] { -2.0 }, new[] { 4.0 }, new[] { -2.0 }, new[] { 3.0 })]
    [InlineData(new[] { -3.0 }, new[] { 3.0 }, new[] { 0.0, -5.0 }, new[] { 1.0, 5.0 }, new[] { 0.0, -3.0 }, new[] { 1.0, 3.0 })]
    [InlineData(new[] { 0.0, -5.0 }, new[] { 1.0, 5.0 }, new[] { -3.0 }, new[] { 3.0 }, new[] { 0.0, -3.0 }, new[] { 1.0, 3.0 })]
    [InlineData(new[] { 0.0, -5.0 }, new[] { 1.0, 5.0 }, new[] { -1.0, -2.0 }, new[] { 2.0, 2.0 }, new[] { 0.0, -2.0 }, new[] { 1.0, 2.0 })]
    public void CombinedTestFunction_IntersectsBoundsPerVariable(
        double[] firstMin, double[] firstMax, double[] secondMin, double[] secondMax, double[] expectedMin, double[] expectedMax)
    {
        var first = new BoundedFunction(RealVector.Create(firstMin), RealVector.Create(firstMax));
        var second = new BoundedFunction(RealVector.Create(secondMin), RealVector.Create(secondMax));

        var combined = new CombinedTestFunction(first, second);

        combined.Min.ShouldBe(RealVector.Create(expectedMin));
        combined.Max.ShouldBe(RealVector.Create(expectedMax));
    }

    private sealed class BoundedFunction(RealVector min, RealVector max) : ITestFunction
    {
        public int Dimension => 2;
        public RealVector Min { get; } = min;
        public RealVector Max { get; } = max;
        public ObjectiveDirection Objective => ObjectiveDirection.Minimize;
        public double Evaluate(RealVector solution) => 0;
    }
}
