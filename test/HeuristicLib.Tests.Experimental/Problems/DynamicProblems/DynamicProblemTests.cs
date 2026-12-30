using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.DynamicProblems;

public class DynamicProblemTests
{
    [Fact]
    public void Rotation_RedrawsADirectionWithZeroLength()
    {
        // (0.75, 0.5) gives a positive standard normal value and (0.5, 0.75) an exact zero. The rotation angle is the
        // positive value √(2 ln 4); the first direction draws two zeros and is drawn again, which gives e1, then e2.
        var random = new SequenceRandomNumberGenerator(
            0.75, 0.5, 0.75, 0.5, // shift
            0.75, 0.5, // angle
            0.5, 0.75, 0.5, 0.75, // zero direction
            0.75, 0.5, 0.5, 0.75, // e1
            0.5, 0.75, 0.75, 0.5, // e2
            0.75, 0.5, 0.75, 0.5, 0.75, 0.5); // scalings
        using var problem = new DynamicTestFunctionProblem(random, new TestFunctionProblem(new SphereFunction(2)))
        {
            DeviationSigma = new(0, 1, 0, 0)
        };

        problem.UpdateOnce();

        // Rotating by θ in the plane of e1 and e2 turns e1 towards e2.
        var theta = Math.Sqrt(2 * Math.Log(4));
        var rotation = problem.CurrentState.Rotation;
        rotation[0, 0].ShouldBe(Math.Cos(theta), 1e-12);
        rotation[0, 1].ShouldBe(-Math.Sin(theta), 1e-12);
        rotation[1, 0].ShouldBe(Math.Sin(theta), 1e-12);
        rotation[1, 1].ShouldBe(Math.Cos(theta), 1e-12);
        problem.Evaluate([[3.0, 4.0]], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0].ShouldBe(25, 1e-12);
    }

    [Fact]
    public void Rotation_ComposesEachPlaneRotationOnTheLeft()
    {
        // (0.75, 0.5) gives the positive standard normal value √(2 ln 4), which is also each angle θ, and (0.5, 0.75)
        // an exact zero. The first update turns e1 towards e2 by θ, the second e2 towards e3.
        double[] p = [0.75, 0.5];
        double[] z = [0.5, 0.75];
        var random = new SequenceRandomNumberGenerator([
            .. p, .. p, .. p, .. p, // shift, angle
            .. p, .. z, .. z, .. z, .. p, .. z, // e1, e2
            .. p, .. p, .. p, .. p, // scalings
            .. p, .. p, .. p, .. p, // shift, angle
            .. z, .. p, .. z, .. z, .. z, .. p, // e2, e3
            .. p, .. p, .. p, .. p]); // scalings
        using var problem = new DynamicTestFunctionProblem(random, new TestFunctionProblem(new SphereFunction(3)))
        {
            DeviationSigma = new(0, 1, 0, 0)
        };

        problem.UpdateOnce();
        var first = problem.CurrentState;
        problem.UpdateOnce();

        // The planes do not commute, so the second rotation times the first differs from the reverse order, and from
        // either rotation turning the other way.
        var theta = Math.Sqrt(2 * Math.Log(4));
        var (c, s) = (Math.Cos(theta), Math.Sin(theta));
        ShouldBeClose(problem.CurrentState.Rotation, new[,]
        {
            { c, -s, 0 },
            { s * c, c * c, -s },
            { s * s, s * c, c },
        });
        ShouldBeClose(first.Rotation, new[,]
        {
            { c, -s, 0 },
            { s, c, 0 },
            { 0, 0, 1 },
        });

        static void ShouldBeClose(RealMatrix actual, double[,] expected)
        {
            for (var i = 0; i < expected.GetLength(0); i++)
            {
                for (var j = 0; j < expected.GetLength(1); j++)
                {
                    actual[i, j].ShouldBe(expected[i, j], 1e-12);
                }
            }
        }
    }

    // Composition does not reorthogonalize, so rounding errors accumulate. The bound leaves room for rounding, but not
    // for a wrong or unnormalized plane.
    [Fact]
    public void Rotation_StaysOrthogonalOverManyUpdates()
    {
        const int dimension = 8;
        using var problem = new DynamicTestFunctionProblem(RandomNumberGenerator.Create(42),
            new TestFunctionProblem(new SphereFunction(dimension)))
        {
            DeviationSigma = new(0, 1, 0, 0)
        };

        for (var update = 0; update < 1_000; update++)
        {
            problem.UpdateOnce();
        }

        var rotation = problem.CurrentState.Rotation;
        var gram = rotation.Transpose() * rotation;
        for (var i = 0; i < dimension; i++)
        {
            for (var j = 0; j < dimension; j++)
            {
                gram[i, j].ShouldBe(i == j ? 1.0 : 0.0, 1e-12);
            }
        }
    }

    [Fact]
    public void Update_LeavesARetainedStateUnchanged()
    {
        using var problem = new DynamicTestFunctionProblem(RandomNumberGenerator.Create(1),
            new TestFunctionProblem(new SphereFunction(2)))
        {
            DeviationSigma = new(1, 1, 1, 1)
        };
        var initial = problem.CurrentState;

        problem.UpdateOnce();

        problem.CurrentState.Shift.ShouldNotBe([0.0, 0.0]);
        initial.Shift.ShouldBe([0.0, 0.0]);
        initial.Rotation.ShouldBe(RealMatrix.Identity(2));
        initial.InputScaling.ShouldBe([1.0, 1.0]);
        initial.OutputScaling.ShouldBe(1.0);
    }

    // The state scores x as OutputScaling * f(InputScaling ⊙ (Rotation x) + Shift); the expectation composes the
    // sphere by hand from the state's entries.
    [Fact]
    public void Evaluate_ScoresTheTransformationOfTheCurrentState()
    {
        using var problem = new DynamicTestFunctionProblem(RandomNumberGenerator.Create(1),
            new TestFunctionProblem(new SphereFunction(2)))
        {
            DeviationSigma = new(0.5, 0.3, 0.2, 0.1)
        };
        problem.UpdateOnce();
        var state = problem.CurrentState;
        double[] x = [3.0, -4.0];

        var expected = state.OutputScaling * Enumerable.Range(0, 2)
            .Select(i => (state.InputScaling[i] * ((state.Rotation[i, 0] * x[0]) + (state.Rotation[i, 1] * x[1]))) + state.Shift[i])
            .Sum(y => y * y);

        problem.Evaluate([[.. x]], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0].ShouldBe(expected, 1e-12);
    }

    [Fact]
    public void OneDimensionalUpdate_HasNoPlaneToRotate()
    {
        // Every pair gives a nonzero normal draw. A finite source also bounds a failed search for a plane.
        var random = new SequenceRandomNumberGenerator(0.75, 0.5, 0.75, 0.5, 0.75, 0.5, 0.75, 0.5);
        using var problem = new DynamicTestFunctionProblem(random, new TestFunctionProblem(new SphereFunction(1)))
        {
            DeviationSigma = new(0, 1, 0, 0)
        };

        problem.UpdateOnce();

        problem.CurrentEpoch.ShouldBe(1);
        problem.CurrentState.Rotation[0, 0].ShouldBe(1.0);
        problem.Evaluate([[2.0]], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0].ShouldBe(4);
    }

    [Fact]
    public void CancelingTheToken_EndsARunningEvaluationAndLeavesTheProblemUsable()
    {
        using var cancellation = new CancellationTokenSource();
        using var problem = new CancelableProblem(cancellation.Cancel);

        Should.Throw<OperationCanceledException>(() => problem.Evaluate([1], RandomNumberGenerator.Create(42), cancellation.Token));

        // An update waits for the evaluations in flight, so it only succeeds once the canceled one has ended.
        problem.UpdateOnce();
        problem.CurrentEpoch.ShouldBe(1);
    }

    [Fact]
    public void CancelingTheToken_EndsTheEvaluationOfTheInnerTestFunctionProblem()
    {
        using var cancellation = new CancellationTokenSource();
        using var problem = new DynamicTestFunctionProblem(TestRandoms.NoRandom, new CancelableTestFunctionProblem(cancellation.Cancel))
        {
            DeviationSigma = new(0, 0, 0, 0)
        };

        Should.Throw<OperationCanceledException>(
            () => problem.Evaluate([[1.0, 2.0]], RandomNumberGenerator.Create(42), cancellation.Token));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void AnInvalidMaxDegreeOfParallelism_IsRejectedWhenTheProblemIsCreated(int maxDegreeOfParallelism)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new CancelableProblem(() => { }) { MaxDegreeOfParallelism = maxDegreeOfParallelism })
            .ActualValue.ShouldBe(maxDegreeOfParallelism);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    public void ParallelEvaluation_IsRejectedWhenUpdatesApplyAfterEachEvaluation(int maxDegreeOfParallelism)
    {
        Should.Throw<ArgumentException>(() => new CancelableProblem(() => { }, UpdatePolicy.AfterEachEvaluation) { MaxDegreeOfParallelism = maxDegreeOfParallelism })
            .Message.ShouldContain("UpdatePolicy.AfterEachBatchEvaluation");
    }

    [Theory]
    [InlineData(UpdatePolicy.AfterEachEvaluation, 1)]
    [InlineData(UpdatePolicy.AfterEachBatchEvaluation, 2)]
    [InlineData(UpdatePolicy.AfterEachBatchEvaluation, -1)]
    [InlineData(UpdatePolicy.AfterEachIteration, 2)]
    public void ParallelEvaluation_IsAcceptedWhenOneEnvironmentScoresEachBatch(UpdatePolicy updatePolicy, int maxDegreeOfParallelism)
    {
        using var problem = new CancelableProblem(() => { }, updatePolicy) { MaxDegreeOfParallelism = maxDegreeOfParallelism };

        problem.Evaluate([1, 2, 3], RandomNumberGenerator.Create(42), TestContext.Current.CancellationToken)
            .Select(objectiveVector => objectiveVector[0]).ShouldBe([1.0, 2.0, 3.0]);
    }

    private sealed class CancelableProblem(Action evaluating, UpdatePolicy updatePolicy = UpdatePolicy.AfterEachEvaluation) : DynamicProblem<CancelableProblem, int, UnrestrictedSearchSpace<int>>(
        SingleObjective.Minimize, UnrestrictedSearchSpace<int>.Instance, RandomNumberGenerator.Create(0), new EvaluationCountSchedule(10), updatePolicy)
    {
        protected override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random, int epoch) => throw new InvalidOperationException("The batch did not pass its token.");

        protected override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random, int epoch, CancellationToken cancellationToken)
        {
            evaluating();
            cancellationToken.ThrowIfCancellationRequested();
            return candidate;
        }

        protected override void Update() { }
    }

    private sealed class CancelableTestFunctionProblem(Action evaluating) : TestFunctionProblem(new SphereFunction(2))
    {
        public override ObjectiveVector Evaluate(
            RealVector solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            evaluating();
            cancellationToken.ThrowIfCancellationRequested();
            return base.Evaluate(solution, random, cancellationToken);
        }
    }
}
