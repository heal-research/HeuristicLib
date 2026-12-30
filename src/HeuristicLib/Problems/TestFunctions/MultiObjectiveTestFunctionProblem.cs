using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.TestFunctions;

public class MultiObjectiveTestFunctionProblem : RealVectorProblem<MultiObjectiveTestFunctionProblem>
{
    public readonly IMultiObjectiveTestFunction TestFunction;

    public MultiObjectiveTestFunctionProblem(IMultiObjectiveTestFunction testFunction, BoundedRealVectorSearchSpace? searchSpace = null)
        : base(testFunction.Objective, searchSpace ?? CreateSearchSpace(testFunction))
    {
        if (searchSpace is not null)
            ArgumentOutOfRangeException.ThrowIfNotEqual(searchSpace.Length, testFunction.Dimension);
        TestFunction = testFunction;
    }

    public override ObjectiveVector Evaluate(
        RealVector solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return new(TestFunction.Evaluate(solution).AsSpan());
    }

    private static BoundedRealVectorSearchSpace CreateSearchSpace(IMultiObjectiveTestFunction testFunction) =>
        new(testFunction.Dimension, testFunction.Min, testFunction.Max);
}
