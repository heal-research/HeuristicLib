using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Problems.TestFunctions;

/// <summary>
/// The sum of 100 (x[i+1] - x[i]^2)^2 + (x[i] - 1)^2 over consecutive elements, with its minimum of zero at all ones.
/// </summary>
/// <remarks>
/// Described by Rosenbrock (1960), An Automatic Method for Finding the Greatest or Least Value of a Function, The
/// Computer Journal 3(3), and as function F2 by De Jong (1975), An Analysis of the Behavior of a Class of Genetic
/// Adaptive Systems, PhD thesis, University of Michigan, which also defines the domain [-2.048, 2.048].
/// </remarks>
public class RosenbrockFunction(int dimension) : IGradientTestFunction
{

    private const double A = 100;
    public int Dimension { get; } = dimension;
    public RealVector Min { get; } = -2.048;
    public RealVector Max { get; } = 2.048;
    public ObjectiveDirection Objective => ObjectiveDirection.Minimize;

    public double Evaluate(RealVector solution)
    {
        var n = solution.Count;
        var sum = 0.0;
        for (var i = 0; i < n - 1; i++)
        {
            var d = solution[i];
            var d1 = solution[i + 1];
            var t = d1 - d * d;
            var t2 = d - 1;
            sum += A * t * t + t2 * t2;
        }

        return sum;
    }

    public RealVector EvaluateGradient(RealVector solution)
    {
        var n = solution.Count;
        var g = new double[n];
        for (var i = 0; i < n; i++)
        {
            var d = solution[i];
            var sum = 0.0;
            if (i != n - 1)
            {
                var next = solution[i + 1];
                var cubic = 2 * A * d * d * d;
                var cross = -2 * A * next * d;
                sum += 2 * (cross + cubic + d - 1);
            }

            if (i != 0)
            {
                var prev = solution[i - 1];
                sum += 2 * A * (d - prev * prev);
            }

            g[i] = sum;
        }

        return RealVector.FromOwnedArray(g);
    }
}
