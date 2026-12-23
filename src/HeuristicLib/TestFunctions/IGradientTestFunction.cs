using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.TestFunctions;

public interface IGradientTestFunction : ITestFunction
{
    RealVector EvaluateGradient(RealVector solution);
}

public static class GradientTestFunctionExtensions
{
    extension(IGradientTestFunction inner)
    {
        public IGradientTestFunction Shifted(RealVector shiftVector) => new ShiftedGradientTestFunction(shiftVector, inner);

        public IGradientTestFunction Rotated(RealMatrix rotationMatrix) => new RotatedGradientTestFunction(rotationMatrix, inner);

        public IGradientTestFunction Scaled(double[] inputScaling, double outputScaling) => new ScaledGradientTestFunction(inputScaling, outputScaling, inner);
    }
}
