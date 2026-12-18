using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Encodings.Vectors;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Problems.TestFunctions;

/// <summary>
/// Evaluates several test functions of the same dimension as the objectives of one function. The bounds are the
/// intersection of the functions' bounds for each variable.
/// </summary>
public class CombinedTestFunction : IMultiObjectiveTestFunction
{
    public CombinedTestFunction(params IReadOnlyList<ITestFunction> functions)
    {
        Functions = functions.ToImmutableArray();
        Dimension = Functions.Select(f => f.Dimension).Distinct().Single();
        Min = Functions.Select(f => f.Min).Aggregate((a, b) => Combine(a, b, Math.Max));
        Max = Functions.Select(f => f.Max).Aggregate((a, b) => Combine(a, b, Math.Min));
        Objective = MultiObjective.Create(Functions.Select(f => f.Objective).ToArray());
    }

    public ImmutableArray<ITestFunction> Functions { get; }
    public int Dimension { get; }
    public RealVector Min { get; }
    public RealVector Max { get; }
    public ObjectiveDirections Objective { get; }

    public RealVector Evaluate(RealVector solution)
    {
        var objectives = new double[Functions.Length];
        for (var i = 0; i < objectives.Length; i++)
            objectives[i] = Functions[i].Evaluate(solution);
        return RealVector.FromOwnedArray(objectives);
    }

    private static RealVector Combine(RealVector a, RealVector b, Func<double, double, double> combine)
    {
        var result = new double[Vector.BroadcastLength(a, b)];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = combine(a.Count == 1 ? a[0] : a[i], b.Count == 1 ? b[0] : b[i]);
        }

        return RealVector.FromOwnedArray(result);
    }
}
