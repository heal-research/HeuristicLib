using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions.MetaFunctions;

public class RotatedTestFunctionTests
{
    [Fact]
    public void Evaluate_RotatesBeforeEvaluatingTheInnerFunction()
    {
        var rotation = new RealMatrix(new double[,] { { 0, -1 }, { 1, 0 } });
        var function = new RotatedTestFunction(rotation, new RosenbrockFunction(2));

        // (1, 1) is the minimum. Its rotation (-1, 1) has value (1 - (-1))^2 = 4.
        function.Dimension.ShouldBe(2);
        function.Evaluate([1, 1]).ShouldBe(4.0);
    }

    // The matrix must be square and match the dimension of the inner function.
    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 2)]
    [InlineData(3, 3)]
    public void Constructor_RejectsMatricesThatDoNotFitTheInnerFunction(int rows, int columns)
    {
        var rotation = new RealMatrix(new double[rows, columns]);

        Should.Throw<ArgumentException>(() => new RotatedTestFunction(rotation, new SphereFunction(2)))
            .ParamName.ShouldBe("rotation");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Evaluate_RejectsLengthsOnEitherSideOfTheDimension(int length)
    {
        var function = new RotatedTestFunction(RealMatrix.Identity(2), new SphereFunction(2));

        Should.Throw<ArgumentException>(() => function.Evaluate(RealVector.Repeat(1, length)));
    }
}
