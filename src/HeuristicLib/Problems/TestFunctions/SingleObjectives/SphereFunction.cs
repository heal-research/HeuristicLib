using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Problems.TestFunctions;

/// <summary>
/// The sum of squared elements, with its minimum of zero at the origin.
/// </summary>
/// <remarks>
/// Described as function F1 by De Jong (1975), An Analysis of the Behavior of a Class of Genetic Adaptive Systems, PhD
/// thesis, University of Michigan, which also defines the domain [-5.12, 5.12].
/// </remarks>
public class SphereFunction(int dimension) : IGradientTestFunction
{
    public int Dimension { get; } = dimension;
    public RealVector Min { get; } = -5.12;
    public RealVector Max { get; } = 5.12;
    public ObjectiveDirection Objective => ObjectiveDirection.Minimize;

    public double Evaluate(RealVector solution)
    {
        var sum = 0.0;
        foreach (var x in solution)
            sum += x * x;
        return sum;
    }

    public RealVector EvaluateGradient(RealVector solution)
    {
        var g = new double[solution.Count];
        for (var i = 0; i < solution.Count; i++)
        {
            g[i] = 2 * solution[i];
        }

        return RealVector.FromOwnedArray(g);
    }
}
