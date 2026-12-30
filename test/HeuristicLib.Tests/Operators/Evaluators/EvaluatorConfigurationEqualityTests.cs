using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Evaluators;

public class EvaluatorConfigurationEqualityTests
{
    [Fact]
    public void WrappingEvaluator_ExposesConfiguredChildEvaluator()
    {
        var child = new OffsetEvaluator(1);

        new IdentityEvaluator(child).ChildOperator.ShouldBeSameAs(child);
    }

    [Fact]
    public void ConcreteEvaluatorSettings_ArePubliclyReconfigurable()
    {
        var keySelector = new RemainderCacheKeySelector(3);
        var cache = new CachingEvaluator<int, int>(new OffsetEvaluator(1), keySelector) { SizeLimit = 10 };
        var limit = new LimitEvaluator<int>(new OffsetEvaluator(1), 5) { EnforceLimitWithinBatch = true };
        var repeating = new RepeatingEvaluator<int>(new OffsetEvaluator(1), 2);

        cache.KeySelector.ShouldBe(keySelector);
        cache.ShouldBe(new CachingEvaluator<int, int>(new OffsetEvaluator(1), new RemainderCacheKeySelector(3)) { SizeLimit = 10 });
        new CachingEvaluator<int>(new OffsetEvaluator(1)).KeySelector
            .ShouldBeSameAs(CacheKeySelection<int>.Identity);
        cache.SizeLimit.ShouldBe(10);
        (limit with { MaximumEvaluations = 7 }).ShouldNotBe(limit);
        repeating.Repetitions.ShouldBe(2);
        repeating.Aggregator.ShouldBe(ObjectiveVectorAggregation.Mean);
    }

    [Fact]
    public void SingleCandidateEvaluator_WithDifferentMaxDegreeOfParallelism_IsNotEqual()
    {
        var left = new OffsetEvaluator(1);
        var right = left with { MaxDegreeOfParallelism = 2 };

        left.ShouldNotBe(right);
    }

    private sealed record OffsetEvaluator(int Offset) : SingleCandidateEvaluator<int, DummySearchSpace<int>>
    {
        public override ObjectiveVector EvaluateCandidate(int candidate, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) =>
            new(candidate + Offset);
    }

    private sealed record RemainderCacheKeySelector(int Divisor) : ICacheKeySelector<int, int>
    {
        public int SelectKey(int candidate) => candidate % Divisor;
    }

    internal sealed record FirstOfEvaluator
        : MultiOperator<Evaluation, int>
    {
        public FirstOfEvaluator(IReadOnlyList<IOperator<Evaluation, int>> childEvaluators)
            : base(childEvaluators)
        {
        }

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope)
        {
            System.Collections.Immutable.ImmutableArray<IEvaluationExecutor<int>> childOperators = [.. ChildOperators.Select(child => scope.Resolve(child))];
            return new Executor(childOperators);
        }

        private sealed class Executor(ImmutableArray<IEvaluationExecutor<int>> childEvaluators)
            : EvaluationExecutor<int>
        {
            public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random) =>
                childEvaluators[0].Evaluate(candidates, random);

            public override IReadOnlyList<ObjectiveVector>? TryScore(
                Neighbors<int> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
            {
                return null;
            }

            public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(IReadOnlyList<int> candidates, IRandomNumberGenerator random)
            {
                return childEvaluators[0].EvaluateWithinLimit(candidates, random);
            }
        }
    }
    private sealed record IdentityEvaluator : WrappingOperator<Evaluation, int>
    {
        public IdentityEvaluator(IOperator<Evaluation, int> child) : base(child)
        {
        }

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope) => scope.ResolveOperator(ChildOperator);
    }

}
