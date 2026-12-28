#region resource-cache-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

#endregion resource-cache-imports

namespace HEAL.HeuristicLib.Tests.Docs.Extending;

#region resource-cache-authoring
public sealed record MemoizingEvaluator : WrappingOperator<Evaluation, int>
{
    public long? SizeLimit { get; init; }

    public MemoizingEvaluator(IOperator<Evaluation, int> child) : base(child)
    {
    }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
        ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope)
    {
        var child = scope.Resolve(ChildOperator);
        var cache = new EvaluationCache<int>(SizeLimit);
        return new Executor(child, cache);
    }

    private sealed class Executor(
        IEvaluationExecutor<int> child, EvaluationCache<int> cache)
        : EvaluationExecutor<int>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random)
        {
            return Evaluate(candidates, random, child.Evaluate);
        }

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(IReadOnlyList<int> candidates, IRandomNumberGenerator random)
        {
            return Evaluate(candidates, random, child.EvaluateWithinLimit);
        }

        private ObjectiveVector[] Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random,
            Func<IReadOnlyList<int>, IRandomNumberGenerator, IReadOnlyList<ObjectiveVector>> evaluateMiss)
        {
            var results = new ObjectiveVector[candidates.Count];
            for (var i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (!cache.TryGet(candidate, out var result))
                {
                    // The cache synchronizes storage. Expensive child calls run outside storage operations.
                    // Concurrent misses may evaluate the same candidate more than once.
                    if (evaluateMiss([candidate], random.Fork(i)) is not [var evaluated])
                        return results[..i]; // A limit is used up.
                    result = evaluated;
                    cache.Set(candidate, result);
                }
                results[i] = result;
            }
            return results;
        }

        // Scores go past the cache, because looking a neighbor up would need the finished candidate.
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<int> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            return child.TryScore(neighbors, quality, random);
        }
    }
}
public sealed class UnrestrictedIntegerSpace : ISearchSpace<int>
{
    public bool Contains(int candidate) => true;
}
#endregion resource-cache-authoring

public sealed class ResourceCachingDocumentationSpecs
{
    [Fact]
    public async Task SharedExecutorServesConcurrentCallsFromSafeStorage()
    {
#pragma warning disable xUnit1051 // a reader of the published example has no test context
        #region resource-cache-usage
        var evaluator = new ProblemEvaluator<int>();
        var memoized = new MemoizingEvaluator(evaluator) { SizeLimit = 100 };
        var space = new UnrestrictedIntegerSpace();
        var problem = FuncProblem.Create((int candidate) => candidate * candidate, space, SingleObjective.Minimize);
        var evaluations = new Counter();
        var analyzed = memoized.Substitute(evaluator.Invocations.CountingCandidates(evaluations));
        var root = ResolutionScope.Create();
        var scope = root
            .For<int, UnrestrictedIntegerSpace, IProblem<int, UnrestrictedIntegerSpace>>(problem);
        var first = scope.Resolve(analyzed);
        var second = scope.Resolve(analyzed);
        first.Evaluate([1, 2], RandomNumberGenerator.Create(1));
        var results = await Task.WhenAll(
            Task.Run(() => first.Evaluate([1, 2, 3], RandomNumberGenerator.Create(2))),
            Task.Run(() => second.Evaluate([1, 2, 3], RandomNumberGenerator.Create(3))));
        #endregion resource-cache-usage
#pragma warning restore xUnit1051

        results.ShouldAllBe(result => result.Select(vector => vector[0]).SequenceEqual(new[] { 1.0, 4.0, 9.0 }));
        root.Results.Result(evaluations).CurrentCount.ShouldBeInRange(3, 4);
        var before = root.Results.Result(evaluations).CurrentCount;
        second.Evaluate([3], RandomNumberGenerator.Create(4));
        root.Results.Result(evaluations).CurrentCount.ShouldBe(before);
    }

}
