using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

public sealed class BestOfOperatorTests
{
    private static int Evaluations(IOperator<Mutation, RealVector> mutator, IOperator<Evaluation, RealVector> evaluator, params double[] values)
    {
        var counter = new Counter();
        var scope = Scope();
        scope.Resolve(mutator.Substitute(evaluator.Invocations.CountingCandidates(counter))).Mutate(Vectors(values), Rng());
        return (int)scope.Resolve(counter).CurrentCount;
    }

    [Fact]
    public void BestOf_KeepsTheBestTrialOfEachItem()
    {
        var random = Rng();
        var trials = Enumerable.Range(0, 5).Select(trial => Scope().Resolve(new Noise()).Mutate(Vectors(1, -2, 3), random.Fork(trial).Fork("ChildOperator")).Numbers()).ToArray();
        var expected = Enumerable.Range(0, 3).Select(item => trials.Select(trial => trial[item]).MinBy(Math.Abs)).ToArray();

        Mutate(new Noise().BestOf(5), 1, -2, 3).ShouldBe(expected);
    }

    [Fact]
    public void BestOf_WorksForEveryRoleThatReturnsCandidates()
    {
        var single = Math.Abs(Scope().Resolve(new Uniform()).Create(1, Rng()).Numbers()[0]);
        single.ShouldBeGreaterThan(0.01);

        Scope().Resolve(new Uniform().BestOf(500)).Create(1, Rng()).Numbers()[0].ShouldBeLessThan(0.01);
        Scope().Resolve(new RandomParent().BestOf(50)).Cross([.. Vectors(4, 1, 2, 3).ToParentPairs()], Rng()).Numbers().ShouldBe([1, 2]);
        Math.Abs(Refine(new Noise().AsRefiner().BestOf(500), 0.3)[0]).ShouldBeLessThan(0.01);
    }

    [Fact]
    public void BestOf_CostsOneEvaluationPerTrialAndItem()
    {
        var evaluator = new ProblemEvaluator<RealVector>();

        Evaluations(new Noise().BestOf(5, evaluator), evaluator, 1, 2, 3).ShouldBe(15);
        Evaluations(new Noise().BestOf(1, evaluator), evaluator, 1, 2, 3).ShouldBe(0);
    }

    [Fact]
    public void BestOf_DoesNotEvaluateAnEmptyBatch()
    {
        var evaluator = new ProblemEvaluator<RealVector>();
        var counter = new Counter();
        var scope = Scope();

        scope.Resolve(new Noise().BestOf(5, evaluator).Substitute(evaluator.Invocations.Counting(counter))).Mutate([], Rng()).ShouldBeEmpty();

        scope.Resolve(counter).CurrentCount.ShouldBe(0);
    }
}
