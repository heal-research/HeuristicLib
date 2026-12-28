using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.TestFunctions;

public interface IMultiObjectiveTestFunction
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

    ObjectiveDirections Objective { get; }
    RealVector Evaluate(RealVector solution);
}
