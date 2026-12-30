using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Evaluators;

public class RepeatedEvaluatorTests
{
    [Fact]
    public void RepeatedEvaluator_UsesMeanObjectiveAggregation_ByDefault()
    {
        var problem = CreateProblem();
        var evaluator = new StatefulObjectiveEvaluator().AsRepeated(repetitions: 3);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(evaluator, problem);

        var objectiveVectors = executor.Evaluate([7], RandomNumberGenerator.Create(1));

        objectiveVectors.Single().ShouldBe(new ObjectiveVector(2.0));
    }

    [Fact]
    public void RepeatedEvaluator_AggregatesEachCandidatePositionally()
    {
        var problem = CreateProblem();
        var evaluator = new ProblemEvaluator<int>()
            .AsRepeated(repetitions: 2);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(evaluator, problem);

        var objectiveVectors = executor.Evaluate([3, 5, 8], RandomNumberGenerator.Create(1));

        objectiveVectors.ShouldBe([new ObjectiveVector(3.0), new ObjectiveVector(5.0), new ObjectiveVector(8.0)]);
    }

    private static FuncProblem<int, DummySearchSpace<int>> CreateProblem()
    {
        return FuncProblem.Create<int, DummySearchSpace<int>>(
            evaluateFunc: static genotype => genotype,
            encoding: DummySearchSpace<int>.Instance,
            objective: SingleObjective.Minimize);
    }

    private sealed record StatefulObjectiveEvaluator
        : Evaluator<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>
    {

        protected override IEvaluationExecutor<int> CreateExecutor<TRunSearchState>(ResolutionScope<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, TRunSearchState> scope) =>
        new Executor(scope.Problem);

        private sealed class Executor(FuncProblem<int, DummySearchSpace<int>> problem)
            : EvaluationExecutor<int>
        {
            private int invocations;

            public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random)
            {
                var calls = Interlocked.Increment(ref invocations);
                return candidates.Select(_ => problem.Evaluate(calls, random)).ToArray();
            }

            public override IReadOnlyList<ObjectiveVector>? TryScore(
                Neighbors<int> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
            {
                return null;
            }

            public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(IReadOnlyList<int> candidates, IRandomNumberGenerator random)
            {
                return Evaluate(candidates, random);
            }
        }
    }
}
