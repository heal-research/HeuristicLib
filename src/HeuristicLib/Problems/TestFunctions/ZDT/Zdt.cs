using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Problems.TestFunctions;

/// <summary>
/// Base of the real-valued ZDT problems, which minimize f1(x1) and f2(x) = g(x2..xn) h(f1, g), on [0, 1]^n
/// unless a problem sets other bounds. The Pareto-optimal front is formed with g = 1.
/// </summary>
/// <remarks>
/// Described by Zitzler, Deb and Thiele (2000), Comparison of Multiobjective Evolutionary Algorithms: Empirical
/// Results, Evolutionary Computation 8(2), with n = 30 for ZDT1 to ZDT3 and n = 10 for ZDT4 and ZDT6.
/// </remarks>
public abstract class Zdt : IMultiObjectiveGradientTestFunction
{
    protected Zdt(int dimension)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dimension, 2);
        Dimension = dimension;
    }

    public int Dimension { get; }
    public RealVector Min { get; protected init; } = 0;
    public RealVector Max { get; protected init; } = 1;
    public ObjectiveDirections Objective => MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize);

    public RealVector Evaluate(RealVector solution)
    {
        var g = G(solution);
        var f1 = F1(solution);
        var h = H(f1, g);

        return [f1, g * h];
    }

    public RealVector[] EvaluateGradient(RealVector solution)
    {
        var g = G(solution);
        var f1 = F1(solution);
        var f1Grad = F1Gradient(solution);
        var h = H(f1, g);
        var gGrad = GGradient(solution);
        var (dhDf1, dhDg) = HGradient(f1, g);
        var grad = gGrad * (g * dhDg + h);
        grad += f1Grad * (g * dhDf1);

        return [f1Grad, grad];
    }

    protected virtual double F1(RealVector solution) => solution[0];

    protected virtual RealVector F1Gradient(RealVector solution)
    {
        var r = new double[solution.Count];
        r[0] = 1.0;

        return RealVector.FromOwnedArray(r);
    }

    protected abstract double G(RealVector solution);
    protected abstract RealVector GGradient(RealVector solution);
    protected abstract double H(double f1, double g);
    protected abstract (double dh_df1, double dh_dg) HGradient(double f1, double g);

    public MultiObjectiveTestFunctionProblem AsProblem() => new(this, new BoundedRealVectorSearchSpace(Dimension, Min, Max));
}
