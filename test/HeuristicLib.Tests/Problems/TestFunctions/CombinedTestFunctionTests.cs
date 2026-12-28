using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.TestFunctions;

public class CombinedTestFunctionTests
{
    // At (1, 2) the sphere is 1 + 4 = 5 and Rosenbrock is 100 (2 - 1^2)^2 + (1 - 1)^2 = 100.
    [Fact]
    public void Evaluate_ListsTheValueOfEachFunctionInOrder()
    {
        var combined = new CombinedTestFunction(new SphereFunction(2), new RosenbrockFunction(2));

        combined.Evaluate([1.0, 2.0]).ShouldBe(RealVector.Create(5.0, 100.0));
    }
}
