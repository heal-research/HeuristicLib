using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.TestFunctions;

public class CombinedGradientTestFunction(params IReadOnlyList<IGradientTestFunction> functions)
    : CombinedTestFunction(functions), IMultiObjectiveGradientTestFunction
{
    private readonly ImmutableArray<IGradientTestFunction> functions = functions.ToImmutableArray();

    public RealVector[] EvaluateGradient(RealVector solution) => functions.Select(x => x.EvaluateGradient(solution)).ToArray();
}
