using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Problems.TestFunctions;

public interface ITestFunction
{
    int Dimension { get; }

    /// <summary>
    /// The lower bounds of the variables, with length 1 to bound every variable or length <see cref="Dimension"/>.
    /// </summary>
    RealVector Min { get; }

    /// <summary>
    /// The upper bounds of the variables, with length 1 to bound every variable or length <see cref="Dimension"/>.
    /// </summary>
    RealVector Max { get; }

    ObjectiveDirection Objective { get; }
    double Evaluate(RealVector solution);
}

public static class TestFunctionExtensions
{
    extension(ITestFunction inner)
    {
        public ITestFunction Shifted(RealVector shiftVector) => new ShiftedTestFunction(shiftVector, inner);

        public ITestFunction Rotated(RealMatrix rotationMatrix) => new RotatedTestFunction(rotationMatrix, inner);

        public ITestFunction Scaled(double[] inputScaling, double outputScaling) => new ScaledTestFunction(inputScaling, outputScaling, inner);
    }
}
