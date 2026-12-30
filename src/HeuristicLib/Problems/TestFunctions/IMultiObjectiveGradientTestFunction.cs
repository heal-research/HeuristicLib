using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.TestFunctions;

public interface IMultiObjectiveGradientTestFunction : IMultiObjectiveTestFunction
{
    RealVector[] EvaluateGradient(RealVector solution);
}
