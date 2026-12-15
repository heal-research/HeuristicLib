using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Problems.TestFunctions;

/// <summary>
/// 10 n plus the sum of x[i]^2 - 10 cos(2 pi x[i]), with its minimum of zero at the origin.
/// </summary>
/// <remarks>
/// Described in two dimensions by Rastrigin (1974), Systems of Extremal Control, Nauka. The n-dimensional form and the
/// domain [-5.12, 5.12] are the ones used by Mühlenbein, Schomisch and Born (1991), The Parallel Genetic Algorithm as
/// Function Optimizer, Parallel Computing 17.
/// </remarks>
public class RastriginFunction(int dimension) : IGradientTestFunction
{

    private const double A = 10;
    private const double PiTwo = 2 * Math.PI;
    public int Dimension { get; } = dimension;
    public RealVector Min { get; } = -5.12;
    public RealVector Max { get; } = 5.12;
    public ObjectiveDirection Objective => ObjectiveDirection.Minimize;

    public double Evaluate(RealVector solution)
    {
        var n = solution.Count;
        var sum = A * n;
        for (var i = 0; i < n; i++)
        {
            var d = solution[i];
            sum += d * d - A * Math.Cos(PiTwo * d);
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
            g[i] = 2 * d + PiTwo * A * Math.Sin(PiTwo * d);
        }

        return RealVector.FromOwnedArray(g);
    }
}
