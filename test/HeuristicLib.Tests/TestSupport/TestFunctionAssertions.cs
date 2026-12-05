using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.TestSupport;

internal static class TestFunctionAssertions
{
    internal static RealVector NumericalGradient(Func<RealVector, double> function, RealVector point, double epsilon = 1e-7)
    {
        var gradient = new double[point.Count];
        for (var i = 0; i < point.Count; i++)
        {
            var plus = point.ToArray();
            var minus = point.ToArray();
            plus[i] += epsilon;
            minus[i] -= epsilon;
            gradient[i] = (function(RealVector.FromOwnedArray(plus)) - function(RealVector.FromOwnedArray(minus))) / (2 * epsilon);
        }
        return RealVector.FromOwnedArray(gradient);
    }

    internal static void AssertVectorApproximatelyEqual(RealVector expected, RealVector actual, double tolerance = 1e-5)
    {
        actual.Count.ShouldBe(expected.Count);
        for (var i = 0; i < expected.Count; i++)
            actual[i].ShouldBe(expected[i], tolerance, $"Gradient component {i}");
    }

    internal static void AssertGradientMatchesFiniteDifferences(IGradientTestFunction function, RealVector point, double tolerance = 1e-5, double epsilon = 1e-7)
    {
        AssertVectorApproximatelyEqual(NumericalGradient(function.Evaluate, point, epsilon), function.EvaluateGradient(point), tolerance);
    }

    internal static void AssertGradientMatchesFiniteDifferences(Zdt function, RealVector point, double tolerance = 1e-5, double epsilon = 1e-7)
    {
        var gradients = function.EvaluateGradient(point);
        gradients.Length.ShouldBe(2);
        for (var objective = 0; objective < 2; objective++)
        {
            var index = objective;
            AssertVectorApproximatelyEqual(NumericalGradient(x => function.Evaluate(x)[index], point, epsilon), gradients[index], tolerance);
        }
    }
}
