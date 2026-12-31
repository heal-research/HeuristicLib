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
    public void AppliedIf_AvoidsEvaluationsOfInvalidCandidates()
    {
        var evaluator = Scope().Resolve(new ProblemEvaluator<RealVector>().AppliedIf(new InSearchSpaceCondition<RealVector>(), otherwise: new Penalty()));

        evaluator.Evaluate(Vectors(2, 100, 3), Rng()).Select(quality => quality[0]).ShouldBe([4, 1e9, 9]);
    }

    private sealed record Penalty : SingleCandidateEvaluator<RealVector>
    {
        public override ObjectiveVector EvaluateCandidate(RealVector candidate, IRandomNumberGenerator random) => 1e9;
    }
}
