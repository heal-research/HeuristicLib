using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Problems.TestFunctions;

/// <summary>
/// ZDT5, the binary-encoded ZDT problem: x1 has 30 bits and every further variable 5 bits, f1 = 1 + u(x1), g = sum of
/// v(u(x[i])) with v(u) = 2 + u for u &lt; 5 and v(5) = 1, and h = 1 / f1, where u counts the ones of a variable. The
/// Pareto-optimal front is formed with all further variables set to ones.
/// </summary>
/// <remarks>
/// Described by Zitzler, Deb and Thiele (2000), Comparison of Multiobjective Evolutionary Algorithms: Empirical
/// Results, Evolutionary Computation 8(2), with eleven variables, that is 80 bits.
/// </remarks>
public class Zdt5 : SingleSolutionProblem<Zdt5, BoolVector, BoolVectorSearchSpace>
{
    private readonly int numberOfVariables;

    public Zdt5(int n) : base(MultiObjective.Minimize(2), new BoolVectorSearchSpace(n))
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 35);
        ArgumentOutOfRangeException.ThrowIfNotEqual((n - 30) % 5, 0);
        numberOfVariables = (n - 30) / 5 + 1;
    }

    public override ObjectiveVector Evaluate(BoolVector solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        var g = G(solution);
        var f1 = F1(solution);

        return new ObjectiveVector(f1, g * H(f1, g));
    }

#pragma warning disable S1172
    private static double H(double f1, double d) => 1.0 / f1;
#pragma warning restore S1172

    private static double F1(BoolVector solution) => 1 + U(solution, 0);

    private double G(BoolVector solution)
    {
        var s = 0.0;
        for (var i = 1; i < numberOfVariables; i++)
        {
            var u = U(solution, i);
            s += u == 5 ? 1.0 : 2.0 + u;
        }

        return s;
    }

    private static int U(BoolVector solution, int varIdx)
    {
        var sum = 0;
        var start = varIdx == 0 ? 0 : 30 + (varIdx - 1) * 5;
        var end = start + (varIdx == 0 ? 30 : 5);
        for (var i = start; i < end; i++)
        {
            if (solution[i])
            {
                sum++;
            }
        }

        return sum;
    }
}
