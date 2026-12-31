using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

public sealed class ConditionalOperatorTests
{
    [Fact]
    public void AppliedIf_ChangesOnlyMatchingCandidatesAndKeepsTheOrder()
    {
        var outside = new OutsideSearchSpaceCondition<RealVector>();

        Refine(new Halve().AppliedIf(outside), 8, 2, 10, 4).ShouldBe([4, 2, 5, 4]);
        Mutate(new Add(1).AppliedIf(outside), 8, 2).ShouldBe([9, 2]);
        Mutate(new Add(1).AppliedIf(outside), 1, 2).ShouldBe([1, 2]);
        Mutate(new Add(1).AppliedIf(outside)).ShouldBeEmpty();
    }

    [Fact]
    public void AppliedIf_LeavesTheOtherCandidatesToAnotherOperator()
    {
        var outside = new OutsideSearchSpaceCondition<RealVector>();

        Mutate(new Add(-5).AppliedIf(outside, otherwise: new Add(1)), 8, 2, 10, 4).ShouldBe([3, 3, 5, 5]);
        Refine(new Clamp().AppliedIf(outside, otherwise: new Halve()), 8, 2).ShouldBe([5.12, 1]);
    }

    [Fact]
    public void AppliedIf_NeedsOneResultPerCandidate()
    {
        var mutator = new DropLast().AppliedIf(new OutsideSearchSpaceCondition<RealVector>());

        Should.Throw<InvalidOperationException>(() => Mutate(mutator, 8, 9));
    }

    [Fact]
    public void AppliedIf_AvoidsEvaluationsOfInvalidCandidates()
    {
        var problemEvaluator = new ProblemEvaluator<RealVector>();
        var evaluations = new Counter();
        var scope = Scope();
        var evaluator = scope.Resolve(problemEvaluator.AppliedIf(new InSearchSpaceCondition<RealVector>(), otherwise: new Penalty())
            .Substitute(problemEvaluator.Invocations.CountingCandidates(evaluations)));

        evaluator.Evaluate(Vectors(2, 100, 3), Rng()).Select(quality => quality[0]).ShouldBe([4, 1e9, 9]);

        scope.Resolve(evaluations).CurrentCount.ShouldBe(2);
    }

    private sealed record DropLast : StatelessMutator<RealVector>
    {
        public override IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random) => [.. parents.SkipLast(1)];
    }

    private sealed record Penalty : SingleCandidateEvaluator<RealVector>
    {
        public override ObjectiveVector EvaluateCandidate(RealVector candidate, IRandomNumberGenerator random) => 1e9;
    }
}
