using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Problems.TestFunctions;

/// <summary>
/// -20 exp(-0.2 sqrt(mean of x[i]^2)) - exp(mean of cos(2 pi x[i])) + 20 + e, with its minimum of zero at the origin.
/// </summary>
/// <remarks>
/// Described by Ackley (1987), A Connectionist Machine for Genetic Hillclimbing, Kluwer, and given in this
/// n-dimensional form by Bäck, Rudolph and Schwefel (1993), Evolutionary Programming and Evolution Strategies:
/// Similarities and Differences, Proceedings of the Second Annual Conference on Evolutionary Programming. The domain
/// [-32.768, 32.768] is the one used by Bäck (1996), Evolutionary Algorithms in Theory and Practice, Oxford University
/// Press.
/// </remarks>
public class AckleyFunction(int dimension) : IGradientTestFunction
{

    private const double A = 20;
    private const double B = 0.2;
    private const double PiTwo = 2 * Math.PI;
    public int Dimension { get; } = dimension;
    public RealVector Min { get; } = -32.768;
    public RealVector Max { get; } = 32.768;
    public ObjectiveDirection Objective => ObjectiveDirection.Minimize;

    public double Evaluate(RealVector solution)
    {
        var n = solution.Count;
        var sumSquares = 0.0;
        var sumCosines = 0.0;
        for (var i = 0; i < n; i++)
        {
            var d = solution[i];
            sumSquares += d * d;
            sumCosines += Math.Cos(PiTwo * d);
        }

        sumSquares /= n;
        sumSquares = Math.Sqrt(sumSquares);
        sumCosines /= n;

        return -A * Math.Exp(-B * sumSquares) - Math.Exp(sumCosines) + A + Math.E;
    }

    public RealVector EvaluateGradient(RealVector solution)
    {
        var n = solution.Count;
        var sumSquares = 0.0;
        var sumCosines = 0.0;
        for (var i = 0; i < n; i++)
        {
            var d = solution[i];
            sumSquares += d * d;
            sumCosines += Math.Cos(PiTwo * d);
        }

        sumSquares /= n;
        sumSquares = Math.Sqrt(sumSquares);
        if (sumSquares.IsAlmost(0.0, 1e-15))
        {
            return RealVector.FromOwnedArray(new double[n]);
        }

        sumCosines /= n;

        var res = new double[n];
        for (var i = 0; i < n; i++)
        {
            var x = solution[i];
            var s1 = A * B * x * Math.Exp(-B * sumSquares) / (n * sumSquares);
            var s2 = PiTwo * Math.Sin(PiTwo * x) * Math.Exp(sumCosines) / n;
            res[i] = s1 + s2;
        }

        return RealVector.FromOwnedArray(res);
    }
}
