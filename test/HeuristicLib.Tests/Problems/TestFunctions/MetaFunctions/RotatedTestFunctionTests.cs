using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions.MetaFunctions;

public class RotatedTestFunctionTests
{
    [Fact]
    public void Evaluate_ShouldEvaluateInnerFunctionOnRotatedVector()
    {
        var rotation = new RealMatrix(new double[,]
        {
            { 0, -1 },
            { 1, 0 }
        });
        var inner = new SphereFunction(2);
        var function = new RotatedTestFunction(rotation, inner);
        RealVector x = [3.0, 4.0];

        var result = function.Evaluate(x);

        // Rotation gives (-4, 3), sphere value stays 25
        result.ShouldBe(25.0, 1e-12);
    }

    [Fact]
    public void Dimension_ShouldBeTakenFromRotationRows()
    {
        var rotation = RealMatrix.Identity(2);
        var inner = new SphereFunction(2);
        var function = new RotatedTestFunction(rotation, inner);

        function.Dimension.ShouldBe(2);
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenMatrixIsNotSquare()
    {
        var nonSquare = new RealMatrix(new double[,]
        {
            { 1, 0, 0 },
            { 0, 1, 0 }
        });

        Should.Throw<ArgumentException>(() => new RotatedTestFunction(nonSquare, new SphereFunction(2)));
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenMatrixSizeDoesNotMatchInnerDimension()
    {
        Should.Throw<ArgumentException>(() => new RotatedTestFunction(RealMatrix.Identity(3), new SphereFunction(2)));
    }

    [Fact]
    public void Evaluate_ShouldThrow_WhenVectorLengthDoesNotMatchMatrixColumns()
    {
        var function = new RotatedTestFunction(RealMatrix.Identity(2), new SphereFunction(2));
        RealVector vector = [1.0, 2.0, 3.0];

        Should.Throw<ArgumentException>(() => function.Evaluate(vector));
    }
}
