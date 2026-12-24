using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.TestFunctions;

// This is an example problem that fully uses the standard search space of real vectors and only the standard operators.
public class TestFunctionProblem : RealVectorProblem<TestFunctionProblem>
{
    public readonly ITestFunction TestFunction;

    public TestFunctionProblem(ITestFunction testFunction)
        : base(SingleObjective.Create(testFunction.Objective), CreateSearchSpace(testFunction))
    {
        TestFunction = testFunction;
    }

    public override ObjectiveVector Evaluate(RealVector solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default) => TestFunction.Evaluate(solution);

    private static BoundedRealVectorSearchSpace CreateSearchSpace(ITestFunction testFunction) =>
        new(testFunction.Dimension, testFunction.Min, testFunction.Max);
}
