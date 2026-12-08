using HEAL.HeuristicLib.Encodings.RealVectors;

namespace HEAL.HeuristicLib.Problems.TestFunctions;

/// <summary>
/// ZDT4, with g = 1 + 10 (n - 1) + sum(x[i]^2 - 10 cos(4 pi x[i])) over x2..xn and h = 1 - sqrt(f1 / g), on
/// [0, 1] for x1 and [-5, 5] for x2..xn, which has 21^9 local Pareto-optimal fronts for n = 10.
/// </summary>
/// <remarks>
/// Described by Zitzler, Deb and Thiele (2000), Comparison of Multiobjective Evolutionary Algorithms: Empirical
/// Results, Evolutionary Computation 8(2).
/// </remarks>
public class Zdt4 : Zdt
{
    public Zdt4(int dimension) : base(dimension)
    {
        Min = [0, .. Enumerable.Repeat(-5.0, dimension - 1)];
        Max = [1, .. Enumerable.Repeat(5.0, dimension - 1)];
    }

    protected override double G(RealVector solution)
    {
        var count = solution.Count;
        double g = 0;
        for (var i = 1; i < count; i++)
        {
            var x = solution[i];
            g += x * x - 10 * Math.Cos(4 * Math.PI * x);
        }

        g += 10 * (count - 1) + 1;

        return g;
    }

    protected override RealVector GGradient(RealVector solution)
    {
        var count = solution.Count;
        var res = new double[count];
        for (var i = 1; i < res.Length; i++)
        {
            var x = solution[i];
            res[i] = 2 * x + 40 * Math.PI * Math.Sin(4 * Math.PI * x);
        }

        return RealVector.FromOwnedArray(res);
    }

    protected override double H(double f1, double g) => 1 - Math.Sqrt(f1 / g);

    protected override (double dh_df1, double dh_dg) HGradient(double f1, double g)
    {
        var f1Safe = Math.Max(f1, 1e-12);
        var r = Math.Sqrt(f1Safe / g);

        return (-0.5 * r / f1Safe, 0.5 * r / g);
    }
}
