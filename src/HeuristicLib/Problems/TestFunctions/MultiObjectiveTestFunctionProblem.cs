using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.TestFunctions;

public class MultiObjectiveTestFunctionProblem : RealVectorProblem<MultiObjectiveTestFunctionProblem>
{
    public readonly IMultiObjectiveTestFunction TestFunction;

    public MultiObjectiveTestFunctionProblem(IMultiObjectiveTestFunction testFunction) : base(testFunction.Objective, GetEncoding(testFunction))
    {
        TestFunction = testFunction;
    }

    public MultiObjectiveTestFunctionProblem(IMultiObjectiveTestFunction testFunction, BoundedRealVectorSearchSpace searchSpace) : base(testFunction.Objective, searchSpace)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(searchSpace.Length, testFunction.Dimension);
        TestFunction = testFunction;
    }

    public override ObjectiveVector Evaluate(RealVector solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default) => new(TestFunction.Evaluate(solution));

    private static BoundedRealVectorSearchSpace GetEncoding(IMultiObjectiveTestFunction testFunction) => new(testFunction.Dimension, testFunction.Min, testFunction.Max);
}
