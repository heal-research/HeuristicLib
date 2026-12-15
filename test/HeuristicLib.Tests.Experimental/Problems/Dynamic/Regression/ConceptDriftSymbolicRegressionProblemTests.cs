using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Problems.Dynamic.Regression;

public sealed class ConceptDriftSymbolicRegressionProblemTests
{
    [Fact]
    public void Update_ReplacesWholeTargetAndRecurrenceRestoresData()
    {
        var first = Variable("x").Build();
        var second = (Variable("x") * Variable("x")).Build();
        using var problem = CreateProblem([first, second], 0.2);
        var initialData = problem.CurrentData;
        var referenceLoss = problem.Evaluate([first], TestRandoms.NoRandom)[0][0];

        problem.UpdateOnce();

        problem.CurrentTarget.ShouldBeSameAs(second);
        problem.CurrentData.Inputs.ShouldBeSameAs(initialData.Inputs);
        var expectedDelta = new[] { 0.0, 2.0, 6.0 };
        for (var i = 0; i < expectedDelta.Length; i++)
            (problem.CurrentData.Target.Values.Span[i] - initialData.Target.Values.Span[i]).ShouldBe(expectedDelta[i], 1e-12);
        problem.Evaluate([second], TestRandoms.NoRandom)[0][0].ShouldBe(referenceLoss, 1e-12);
        problem.Evaluate([first], TestRandoms.NoRandom)[0][0].ShouldBeGreaterThan(referenceLoss);

        problem.UpdateOnce();

        problem.CurrentEpoch.ShouldBe(2);
        problem.CurrentTarget.ShouldBeSameAs(first);
        problem.CurrentData.Target.Values.ToArray().ShouldBe(initialData.Target.Values.ToArray());
    }

    [Fact]
    public void Evaluations_AreStableAndThresholdEvaluationUsesOldTarget()
    {
        var first = Variable("x").Build();
        var second = (Variable("x") * Variable("x")).Build();
        using var problem = CreateProblem([first, second], schedule: new EvaluationCountSchedule(2));
        var initialData = problem.CurrentData;

        problem.Evaluate([first], TestRandoms.NoRandom)[0][0].ShouldBe(0);
        problem.Evaluate([first], TestRandoms.NoRandom)[0][0].ShouldBe(0);
        problem.CurrentData.ShouldBeSameAs(initialData);
        problem.Evaluate([first], TestRandoms.NoRandom)[0][0].ShouldBe(40.0 / 3, 1e-12);
        problem.CurrentEpoch.ShouldBe(1);
    }

    [Fact]
    public void Construction_SnapshotsSequenceAndReproducesNoise()
    {
        var first = Variable("x").Build();
        var sequence = new[] { first, first };
        using var problem = CreateProblem(sequence, 0.5);
        using var sameSeed = CreateProblem(sequence, 0.5);
        sequence[1] = Constant(42).Build();

        problem.CurrentData.Target.Values.ToArray().ShouldBe(sameSeed.CurrentData.Target.Values.ToArray());
        problem.UpdateOnce();
        problem.CurrentTarget.ShouldBeSameAs(first);
        problem.CurrentData.Target.Values.ToArray().ShouldBe(sameSeed.CurrentData.Target.Values.ToArray());
    }

    [Fact]
    public void Construction_RejectsEmptySequenceAndInvalidNoise()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => CreateProblem([]));
        Should.Throw<ArgumentOutOfRangeException>(() => DynamicRegressionBenchmarks.CreateFriedmanStationary("bad", 1, noiseStandardDeviation: double.NaN));
        Should.Throw<ArgumentOutOfRangeException>(() => DynamicRegressionBenchmarks.CreateFriedmanStationary("bad", 1, noiseStandardDeviation: -1));
    }

    private static ConceptDriftSymbolicRegressionProblem CreateProblem(
        IReadOnlyList<ExpressionTree> targets, double noise = 0, IEpochSchedule? schedule = null) =>
        new(new DynamicRegressionInstance("test", new DataFrame([new Series<double>("x", [1.0, 2.0, 3.0])]), targets,
                Enumerable.Range(0, targets.Count).ToArray(), noise == 0 ? new double[3] : RandomNumberGenerator.Create(123).NextNormals(3, sigma: noise),
                new RegressionInstanceProvenance("test", "1", 123, [])), Metrics.MSE,
            new ExpressionTreeSearchSpace(30, 8, Symbols.MinimalOperations, ["x"]),
            schedule);
}
