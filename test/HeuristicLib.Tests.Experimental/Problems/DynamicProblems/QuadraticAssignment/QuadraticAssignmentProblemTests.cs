using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.QuadraticAssignment;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.DynamicProblems.QuadraticAssignment;

public static class QuadraticAssignmentProblemHelper
{
    public static QuadraticAssignmentProblemData CreateDefaultA()
    {
        // Example flow and distance matrices for a small QAP instance
        var flowMatrix = new RealMatrix(new double[,] { { 0, 2, 0, 1 }, { 2, 0, 3, 0 }, { 0, 3, 0, 4 }, { 1, 0, 4, 0 } });
        var distanceMatrix = new RealMatrix(new double[,] { { 0, 1, 2, 3 }, { 1, 0, 1, 2 }, { 2, 1, 0, 1 }, { 3, 2, 1, 0 } });

        return new QuadraticAssignmentProblemData(flowMatrix, distanceMatrix);
    }

    public static QuadraticAssignmentProblemData CreateDefaultB()
    {
        // Example flow and distance matrices for a small QAP instance
        var flowMatrix = new RealMatrix(new double[,] { { 0, 0, 0, 0 }, { 1, 0, 0, 0 }, { 1, 1, 0, 0 }, { 1, 1, 1, 0 } });
        var distanceMatrix = new RealMatrix(new double[,] { { 0, 1, 2, 3 }, { 1, 0, 1, 2 }, { 2, 1, 0, 1 }, { 3, 2, 1, 0 } });

        return new QuadraticAssignmentProblemData(flowMatrix, distanceMatrix);
    }
}

public class QuadraticAssignmentProblemTests
{
    [Fact]
    public void Alpha0_EqualsInstanceA()
    {
        var rng = TestRandoms.SystemRandomGenerator(1);
        var a = QuadraticAssignmentProblemHelper.CreateDefaultA();
        var b = QuadraticAssignmentProblemHelper.CreateDefaultB();
        using var dyn = new InterpolatedQuadraticAssignmentProblem(a, b, rng, 0.0, 0.1, true);
        var sol = Permutation.Range(a.Size);
        var costDyn = dyn.Evaluate([sol], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0];
        var costA = new QuadraticAssignmentProblem(a).Evaluate(sol, TestRandoms.NoRandom, TestContext.Current.CancellationToken);
        // Each nonzero flow contributes in both directions for the identity assignment.
        costA[0].ShouldBe(2 * (2 + 3 + 4 + 3));
        costDyn.ShouldBe(costA);
    }

    [Fact]
    public void Alpha1_EqualsInstanceB_AfterSteps()
    {
        var rng = TestRandoms.SystemRandomGenerator(1);
        var a = QuadraticAssignmentProblemHelper.CreateDefaultA();
        var b = QuadraticAssignmentProblemHelper.CreateDefaultB();
        using var dyn = new InterpolatedQuadraticAssignmentProblem(a, b, rng, 0.0, 1.0, true, false);

        dyn.UpdateOnce();
        var sol = Permutation.Range(a.Size);
        var costDyn = dyn.Evaluate([sol], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0];
        var costB = new QuadraticAssignmentProblem(b).Evaluate(sol, TestRandoms.NoRandom, TestContext.Current.CancellationToken);
        costDyn.ShouldBe(costB);
    }

    [Fact]
    public void PingPongAlpha_ReflectsAtBothEnds()
    {
        var a = QuadraticAssignmentProblemHelper.CreateDefaultA();
        var b = QuadraticAssignmentProblemHelper.CreateDefaultB();
        using var problem = new InterpolatedQuadraticAssignmentProblem(a, b, TestRandoms.NoRandom,
            alphaStart: 0, alphaStep: 0.25, pingPong: true);

        foreach (var expected in new[] { 0.25, 0.5, 0.75, 1.0, 0.75, 0.5, 0.25, 0.0, 0.25 })
        {
            problem.UpdateOnce();
            problem.Alpha.ShouldBe(expected);
        }
    }

    [Fact]
    public void SigmaZero_EqualsBaseCostBeforeAndAfterAnUpdate()
    {
        var baseData = QuadraticAssignmentProblemHelper.CreateDefaultA();
        var env = TestRandoms.SystemRandomGenerator(123);

        using var problem = new NoisyFlowQuadraticAssignmentProblem(baseData, env, 0.0);
        var solution = Permutation.Range(baseData.Size);
        var expected = new QuadraticAssignmentProblem(baseData).Evaluate(solution, TestRandoms.NoRandom, TestContext.Current.CancellationToken);

        problem.Evaluate([solution], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0].ShouldBe(expected);
        problem.UpdateOnce();
        problem.Evaluate([solution], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0].ShouldBe(expected);
    }

    // Equal environment streams draw the same noise, so the two costs lie on opposite sides of the base cost.
    [Fact]
    public void NegativeSigma_MirrorsTheNoise()
    {
        var baseData = QuadraticAssignmentProblemHelper.CreateDefaultA();
        var solution = Permutation.Range(baseData.Size);
        var baseCost = new QuadraticAssignmentProblem(baseData)
            .Evaluate(solution, TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0];

        var above = CostWithNoise(2.0) - baseCost;
        var below = CostWithNoise(-2.0) - baseCost;

        Math.Abs(above).ShouldBeGreaterThan(1e-3);
        below.ShouldBe(-above, 1e-9);

        double CostWithNoise(double sigma)
        {
            using var problem = new NoisyFlowQuadraticAssignmentProblem(baseData, TestRandoms.SystemRandomGenerator(123), sigma);
            return problem.Evaluate([solution], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];
        }
    }

    [Fact]
    public void NaNSigma_IsRejected()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new NoisyFlowQuadraticAssignmentProblem(
            QuadraticAssignmentProblemHelper.CreateDefaultA(), TestRandoms.SystemRandomGenerator(123), double.NaN));
    }
}
