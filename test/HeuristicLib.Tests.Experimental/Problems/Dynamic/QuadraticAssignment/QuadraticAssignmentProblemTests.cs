using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.QuadraticAssignment;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Problems.Dynamic.QuadraticAssignment;

public static class QuadraticAssignmentProblemHelper
{
    public static QuadraticAssignmentProblemData CreateDefaultA()
    {
        // Example flow and distance matrices for a small QAP instance
        var flowMatrix = new double[,] { { 0, 2, 0, 1 }, { 2, 0, 3, 0 }, { 0, 3, 0, 4 }, { 1, 0, 4, 0 } };
        var distanceMatrix = new double[,] { { 0, 1, 2, 3 }, { 1, 0, 1, 2 }, { 2, 1, 0, 1 }, { 3, 2, 1, 0 } };

        return new QuadraticAssignmentProblemData(flowMatrix, distanceMatrix);
    }

    public static QuadraticAssignmentProblemData CreateDefaultB()
    {
        // Example flow and distance matrices for a small QAP instance
        var flowMatrix = new double[,] { { 0, 0, 0, 0 }, { 1, 0, 0, 0 }, { 1, 1, 0, 0 }, { 1, 1, 1, 0 } };
        var distanceMatrix = new double[,] { { 0, 1, 2, 3 }, { 1, 0, 1, 2 }, { 2, 1, 0, 1 }, { 3, 2, 1, 0 } };

        return new QuadraticAssignmentProblemData(flowMatrix, distanceMatrix);
    }
}

public class QuadraticAssignmentProblemTests
{
    public static QuadraticAssignmentProblem CreateDefault()
    {
        var flows = new double[,] { { 0, 2, 0, 1 }, { 2, 0, 3, 0 }, { 0, 3, 0, 4 }, { 1, 0, 4, 0 } };
        var distances = new double[,] { { 0, 1, 2, 3 }, { 1, 0, 1, 2 }, { 2, 1, 0, 1 }, { 3, 2, 1, 0 } };

        return new QuadraticAssignmentProblem(new QuadraticAssignmentProblemData(flows, distances));
    }

    [Fact]
    public void Evaluate_KnownToyInstance_ReturnsExpectedCost()
    {
        var problem = CreateDefault();
        var rng = TestRandoms.SystemRandomGenerator(1);

        // identity assignment: facility i -> location i
        Permutation sol = [0, 1, 2, 3];

        var cost = problem.Evaluate(sol, rng, TestContext.Current.CancellationToken)[0]; // adapt cast if ObjectiveVector differs

        // Compute expected manually for the default matrices you used
        // expected = sum_i sum_j F[i,j] * D[i,j]
        const double expected = 0 * 0 + 2 * 1 + 0 * 2 + 1 * 3
                                + 2 * 1 + 0 * 0 + 3 * 1 + 0 * 2
                                + 0 * 2 + 3 * 1 + 0 * 0 + 4 * 1
                                + 1 * 3 + 0 * 2 + 4 * 1 + 0 * 0;

        cost.ShouldBe(expected, 1e-10);
    }

    [Fact]
    public void Alpha0_EqualsInstanceA()
    {
        var rng = TestRandoms.SystemRandomGenerator(1);
        var a = QuadraticAssignmentProblemHelper.CreateDefaultA();
        var b = QuadraticAssignmentProblemHelper.CreateDefaultB();
        var dyn = new InterpolatedQuadraticAssignmentProblem(a, b, rng, 0.0, 0.1, true);
        var sol = new Permutation(Enumerable.Range(0, a.Size).ToArray());
        var costDyn = dyn.Evaluate([sol], TestRandoms.NoRandom)[0];
        var costA = new QuadraticAssignmentProblem(a).Evaluate(sol, TestRandoms.NoRandom, TestContext.Current.CancellationToken);
        costDyn.ShouldBe(costA);
    }

    [Fact]
    public void Alpha1_EqualsInstanceB_AfterSteps()
    {
        var rng = TestRandoms.SystemRandomGenerator(1);
        var a = QuadraticAssignmentProblemHelper.CreateDefaultA();
        var b = QuadraticAssignmentProblemHelper.CreateDefaultB();
        var dyn = new InterpolatedQuadraticAssignmentProblem(a, b, rng, 0.0, 1.0, true, false);

        dyn.UpdateOnce();
        var sol = new Permutation(Enumerable.Range(0, a.Size).ToArray());
        var costDyn = dyn.Evaluate([sol], TestRandoms.NoRandom)[0];
        var costB = new QuadraticAssignmentProblem(b).Evaluate(sol, TestRandoms.NoRandom, TestContext.Current.CancellationToken);
        costDyn.ShouldBe(costB);
    }

    [Fact]
    public void PingPongAlpha_ReturnsFromOneTowardZero()
    {
        var rng = TestRandoms.SystemRandomGenerator(1);
        var a = QuadraticAssignmentProblemHelper.CreateDefaultA();
        var b = QuadraticAssignmentProblemHelper.CreateDefaultB();
        var dyn = new InterpolatedQuadraticAssignmentProblem(a, b, rng, 0.0, 0.25, true);

        dyn.UpdateOnce();
        dyn.Alpha.ShouldBe(0.25);
        dyn.UpdateOnce();
        dyn.Alpha.ShouldBe(0.5);
        dyn.UpdateOnce();
        dyn.Alpha.ShouldBe(0.75);
        dyn.UpdateOnce();
        dyn.Alpha.ShouldBe(1.0);
        dyn.UpdateOnce();
        dyn.Alpha.ShouldBe(0.75);
        dyn.UpdateOnce();
        dyn.Alpha.ShouldBe(0.5);
    }

    [Fact]
    public void CurrentRearrangementLowerBound_IsFiniteAndNoGreaterThanObservedCosts()
    {
        var rng = TestRandoms.SystemRandomGenerator(1);
        var a = QuadraticAssignmentProblemHelper.CreateDefaultA();
        var b = QuadraticAssignmentProblemHelper.CreateDefaultB();
        var dyn = new InterpolatedQuadraticAssignmentProblem(a, b, rng, 0.0, 0.25, true);

        var lowerBound = dyn.CurrentRearrangementLowerBound()[0];

        double.IsFinite(lowerBound).ShouldBeTrue();
        foreach (var solution in EnumeratePermutations(a.Size))
            lowerBound.ShouldBeLessThanOrEqualTo(dyn.Evaluate([solution], TestRandoms.NoRandom)[0][0]);
    }

    [Fact]
    public void CurrentRearrangementLowerBound_UpdatesWithInterpolatedMatrices()
    {
        var rng = TestRandoms.SystemRandomGenerator(1);
        var a = QuadraticAssignmentProblemHelper.CreateDefaultA();
        var b = QuadraticAssignmentProblemHelper.CreateDefaultB();
        var dyn = new InterpolatedQuadraticAssignmentProblem(a, b, rng, 0.0, 1.0, true, false);
        var alpha0Bound = dyn.CurrentRearrangementLowerBound()[0];

        dyn.UpdateOnce();

        dyn.CurrentRearrangementLowerBound()[0].ShouldNotBe(alpha0Bound);
    }

    [Fact]
    public void SigmaZero_EqualsBaseCost_Always()
    {
        var baseData = QuadraticAssignmentProblemHelper.CreateDefaultA();
        var env = TestRandoms.SystemRandomGenerator(123);

        var dyn = new NoisyFlowQuadraticAssignmentProblem(baseData, env, 0.0);
        var stat = new QuadraticAssignmentProblem(baseData);

        var sol = new Permutation(Enumerable.Range(0, baseData.Size).ToArray());
        var c1 = dyn.Evaluate([sol], TestRandoms.NoRandom)[0];
        var c2 = stat.Evaluate(sol, TestRandoms.NoRandom, TestContext.Current.CancellationToken);

        c1.ShouldBe(c2);

        // After many updates, still equal (since noise is zero)
        for (var i = 0; i < 50; i++)
        {
            dyn.RequestUpdate();
        }

        var c3 = dyn.Evaluate([sol], TestRandoms.NoRandom)[0];
        c3.ShouldBe(c2);
    }

    private static IEnumerable<Permutation> EnumeratePermutations(int size)
    {
        var values = Enumerable.Range(0, size).ToArray();
        foreach (var permutation in Enumerate(values, 0))
            yield return new Permutation(permutation);

        static IEnumerable<int[]> Enumerate(int[] values, int start)
        {
            if (start == values.Length)
            {
                yield return values.ToArray();
                yield break;
            }

            for (var i = start; i < values.Length; i++)
            {
                (values[start], values[i]) = (values[i], values[start]);
                foreach (var permutation in Enumerate(values, start + 1))
                    yield return permutation;
                (values[start], values[i]) = (values[i], values[start]);
            }
        }
    }
}
