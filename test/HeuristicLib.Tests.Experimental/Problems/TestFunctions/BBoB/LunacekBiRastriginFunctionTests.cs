using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions.BBoB;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions.BBoB;

public class LunacekBiRastriginFunctionTests
{
    // One function instance is evaluated concurrently at distinct points, so any state the evaluations share mixes their
    // intermediate vectors. Each concurrent result must equal the sequential value of its point. A race cannot be forced,
    // so the many repetitions in dimension 40 make a shared buffer fail this test with high probability.
    [Fact]
    public void Evaluate_ConcurrentlyAtDistinctPoints_ReturnsTheSequentialValues()
    {
        const int dimension = 40;
        const int evaluations = 4000;
        var function = BBoBSuite.GetProblem(24, dimension, 1);
        var points = Enumerable.Range(0, 8)
                               .Select(k => RealVector.FromOwnedArray(
                                   Enumerable.Range(0, dimension).Select(i => -4.0 + k + 0.01 * i).ToArray()))
                               .ToArray();
        var expected = points.Select(function.Evaluate).ToArray();

        var results = new double[evaluations];
        Parallel.For(0, evaluations, new ParallelOptions { CancellationToken = TestContext.Current.CancellationToken },
            i => results[i] = function.Evaluate(points[i % points.Length]));

        for (var i = 0; i < evaluations; i++)
        {
            results[i].ShouldBe(expected[i % points.Length], $"evaluation {i} of point {i % points.Length}");
        }
    }
}
