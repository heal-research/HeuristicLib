using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions.MetaFunctions;

public class RotatedGradientTestFunctionTests
{
    [Fact]
    public void EvaluateGradient_TransformsTheInnerGradientBackIntoInputCoordinates()
    {
        var rotation = new RealMatrix(new double[,] { { 0, -1 }, { 1, 0 } });
        var function = new RotatedGradientTestFunction(rotation, new RosenbrockFunction(2));

        // At (-1, 1) the Rosenbrock gradient is (-4, 0). The transpose maps it back to (0, 4).
        function.EvaluateGradient([1, 1]).ShouldBe(RealVector.Create(0, 4));
    }
}
