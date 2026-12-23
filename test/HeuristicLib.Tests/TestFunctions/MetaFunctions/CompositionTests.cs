using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.TestFunctions.MetaFunctions;

public class CompositionTests
{
    [Fact]
    public void Decorators_ShouldComposeCorrectly()
    {
        IGradientTestFunction inner = new SphereFunction(2);
        inner = new ShiftedGradientTestFunction([1.0, 2.0], inner);
        inner = new ScaledGradientTestFunction([2.0, 3.0], 5.0, inner);

        RealVector x = [1.0, 1.0];

        var value = inner.Evaluate(x);
        inner.EvaluateGradient(x);

        (value > 0).ShouldBeTrue();
        TestFunctionAssertions.AssertGradientMatchesFiniteDifferences(inner, x);
    }
}
