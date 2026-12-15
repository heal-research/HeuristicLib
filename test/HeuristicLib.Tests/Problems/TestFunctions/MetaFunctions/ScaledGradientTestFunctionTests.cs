using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions.MetaFunctions;

public class ScaledGradientTestFunctionTests
{
    [Fact]
    public void EvaluateGradient_ShouldApplyChainRule()
    {
        var inner = new SphereFunction(2);
        var function = new ScaledGradientTestFunction(
          inputScaling: [2.0, 3.0],
          outputScaling: 5.0,
          inner: inner);

        RealVector x = [1.0, 2.0];

        var gradient = function.EvaluateGradient(x);

        // scaled input = (2, 6)
        // grad inner there = (4, 12)
        // multiply by inputScaling and outputScaling:
        // (4,12) * (2,3) * 5 = (40, 180)
        gradient[0].ShouldBe(40.0, 1e-12);
        gradient[1].ShouldBe(180.0, 1e-12);
    }
}
