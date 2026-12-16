using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions.MetaFunctions;

public class RotatedGradientTestFunctionTests
{
    [Fact]
    public void EvaluateGradient_ShouldReturnExpectedGradient_ForOrthogonalRotationAndSphere()
    {
        var rotation = new RealMatrix(new double[,]
        {
            { 0, -1 },
            { 1, 0 }
        });
        var inner = new SphereFunction(2);
        var function = new RotatedGradientTestFunction(rotation, inner);
        RealVector x = [3.0, 4.0];

        var gradient = function.EvaluateGradient(x);

        // Rx = (-4, 3)
        // grad inner at Rx = 2 * (-4, 3) = (-8, 6)
        // result = R^T * grad = [0 1; -1 0] * (-8, 6) = (6, 8)
        gradient[0].ShouldBe(6.0, 1e-12);
        gradient[1].ShouldBe(8.0, 1e-12);
    }
}
