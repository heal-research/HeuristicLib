using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Evaluators;

public sealed class EvaluationResolutionTests
{
    private static readonly FuncProblem<int, DummySearchSpace<int>> Problem = FuncProblem.Create(static (int x) => x, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
    // The store follows MemoryCache and rejects a negative argument; the configuration setting caches nothing instead.
    [Fact]
    public void Cache_TheStoreRejectsANegativeLimitThatTheConfigurationAccepts()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new EvaluationCache<int>(-1)).ParamName.ShouldBe("sizeLimit");
        var preparations = 0;
        var leaf = new CountingEvaluator(() => preparations++, () => { });
        Resolve(ResolutionScope.Create(TestContext.Current.CancellationToken), leaf.Cached(-1));
        preparations.ShouldBe(1);
    }

    // Size limits: zero stores nothing, and one and two bound storage at that count.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Cache_EntryLimitBoundsStorageAndClearInvalidatesAllEntries(int capacity)
    {
        var cache = new EvaluationCache<int>(capacity);
        for (var key = 0; key < 10; key++)
            cache.Set(key, new ObjectiveVector(key));
        Enumerable.Range(0, 10).Count(key => cache.TryGet(key, out _)).ShouldBeLessThanOrEqualTo(capacity);
        cache.Clear();
        Enumerable.Range(0, 10).Select(key => cache.TryGet(key, out _)).ShouldAllBe(found => !found);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(2L)]
    public void Cache_DiscardedExecutionReleasesCachedCandidatesAndResults(long? sizeLimit)
    {
        var source = new ProblemEvaluator<object>().Cached(sizeLimit);
        var problem = FuncProblem.Create(static (object _) => 1.0, DummySearchSpace<object>.Instance, SingleObjective.Minimize);
        var (candidate, result) = CreateCachedReferences(source, problem);

        // Collection of discarded cache entries is the behavior under test.
        for (var attempt = 0; attempt < 4 && (candidate.IsAlive || result.IsAlive); attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        candidate.IsAlive.ShouldBeFalse();
        result.IsAlive.ShouldBeFalse();
        GC.KeepAlive(source);
        GC.KeepAlive(problem);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static (WeakReference Candidate, WeakReference Result) CreateCachedReferences(IOperator<Evaluation, object> source, FuncProblem<object, DummySearchSpace<object>> problem)
        {
            var scope = ResolutionScope.Create();
            var executor = scope.Resolve<object, DummySearchSpace<object>, FuncProblem<object, DummySearchSpace<object>>>(source, problem);
            var candidate = new object();
            var result = executor.Evaluate([candidate], RandomNumberGenerator.Create(1)).Single();
            executor.Evaluate([candidate], RandomNumberGenerator.Create(2)).Single().ShouldBeSameAs(result);
            return (new WeakReference(candidate), new WeakReference(result));
        }
    }

    // Size limit classes: zero, negative and the smallest value cache nothing.
    [Theory]
    [InlineData(long.MinValue)]
    [InlineData(-1L)]
    [InlineData(0L)]
    public void Cache_WithoutAPositiveSizeLimitReturnsResultsWithoutCachingThem(long sizeLimit)
    {
        var calls = 0;
        var source = new CachingEvaluator<int>(new CountingEvaluator(() => { }, () => calls++)) { SizeLimit = sizeLimit };
        var executor = Resolve(ResolutionScope.Create(TestContext.Current.CancellationToken), source);

        Evaluate(executor, 1).ShouldBe([new ObjectiveVector(101)]);
        Evaluate(executor, 1).ShouldBe([new ObjectiveVector(201)]);
        calls.ShouldBe(2);
    }

    [Fact]
    public void Cache_SharedEvaluatorPreservesResultsAndObservesOnlyUncachedChildCalls()
    {
        var preparations = 0;
        var calls = 0;
        var reports = new List<int>();
        var leaf = new CountingEvaluator(() => preparations++, () => calls++);
        var source = new CachingEvaluator<int>(leaf);
        var reporting = source.Substitute(leaf, evaluator => new ReportingEvaluator(evaluator, reports.AddRange));
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var first = Resolve(scope, reporting);
        var second = Resolve(scope, reporting);

        Evaluate(first, 1).ShouldBe([new ObjectiveVector(101)]);
        Evaluate(second, 1).ShouldBe([new ObjectiveVector(101)]);
        Evaluate(second, 2).ShouldBe([new ObjectiveVector(202)]);
        Evaluate(first, 2).ShouldBe([new ObjectiveVector(202)]);
        reports.ShouldBe([1, 2]);
        preparations.ShouldBe(1);
        calls.ShouldBe(2);

        Evaluate(Resolve(ResolutionScope.Create(TestContext.Current.CancellationToken), source), 1).ShouldBe([new ObjectiveVector(101)]);
        preparations.ShouldBe(2);
        calls.ShouldBe(3);
    }

    [Fact]
    public void Limit_SharedEvaluatorSharesTheRemainingBudget()
    {
        var preparations = 0;
        var calls = 0;
        var leaf = new CountingEvaluator(() => preparations++, () => calls++);
        var source = new LimitEvaluator<int>(leaf, 2) { FallbackObjectiveVector = new ObjectiveVector(-1), EnforceLimitWithinBatch = true };
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var first = Resolve(scope, source);
        var second = Resolve(scope, source);

        Evaluate(first, 1).ShouldBe([new ObjectiveVector(101)]);
        Evaluate(second, 2, 3).ShouldBe([new ObjectiveVector(202), new ObjectiveVector(-1)]);
        Evaluate(first, 4).ShouldBe([new ObjectiveVector(-1)]);
        preparations.ShouldBe(1);
        calls.ShouldBe(2);

        Evaluate(Resolve(ResolutionScope.Create(TestContext.Current.CancellationToken), source), 4).ShouldBe([new ObjectiveVector(104)]);
        preparations.ShouldBe(2);
        calls.ShouldBe(3);
    }

    [Fact]
    public void Limit_StrictBatchesConsumeCandidateAllowance()
    {
        var preparations = 0;
        var calls = 0;
        var leaf = new CountingEvaluator(() => preparations++, () => calls++);
        var source = new LimitEvaluator<int>(leaf, 3) { FallbackObjectiveVector = new ObjectiveVector(-1), EnforceLimitWithinBatch = true };
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var first = Resolve(scope, source);
        var second = Resolve(scope, source);

        Evaluate(first, 1, 2).ShouldBe([new ObjectiveVector(101), new ObjectiveVector(102)]);
        Evaluate(second, 3, 4).ShouldBe([new ObjectiveVector(203), new ObjectiveVector(-1)]);
        Evaluate(first, 5).ShouldBe([new ObjectiveVector(-1)]);
        preparations.ShouldBe(1);
        calls.ShouldBe(2);
    }

    [Fact]
    public void Limit_NonStrictBatchesConsumeCandidateAllowance()
    {
        var preparations = 0;
        var calls = 0;
        var leaf = new CountingEvaluator(() => preparations++, () => calls++);
        var source = new LimitEvaluator<int>(leaf, 3) { FallbackObjectiveVector = new ObjectiveVector(-1), EnforceLimitWithinBatch = false };
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var first = Resolve(scope, source);
        var second = Resolve(scope, source);

        Evaluate(first, 1, 2).ShouldBe([new ObjectiveVector(101), new ObjectiveVector(102)]);
        Evaluate(second, 3, 4).ShouldBe([new ObjectiveVector(203), new ObjectiveVector(204)]);
        Evaluate(first, 5).ShouldBe([new ObjectiveVector(-1)]);
        preparations.ShouldBe(1);
        calls.ShouldBe(2);
    }

    private static IEvaluationExecutor<int> Resolve(ResolutionScope scope, IOperator<Evaluation, int> source) =>
        scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(source, Problem);

    private static IReadOnlyList<ObjectiveVector> Evaluate(IEvaluationExecutor<int> executor, params int[] candidates)
    {
        return executor.Evaluate(candidates, RandomNumberGenerator.Create(1));
    }

    private sealed record CountingEvaluator(Action Prepare, Action EvaluateCall) : Evaluator<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>
    {

        protected override IEvaluationExecutor<int> CreateExecutor<TRunSearchState>(ResolutionScope<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, TRunSearchState> scope)
        {
            Prepare();
            return new Executor(this);
        }

        private sealed class Executor(CountingEvaluator evaluator)
            : EvaluationExecutor<int>
        {
            private int invocations;

            public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random)
            {
                evaluator.EvaluateCall();
                var call = ++invocations;
                return candidates.Select(candidate => new ObjectiveVector(candidate + 100 * call)).ToArray();
            }
        }
    }

    // Reports the candidates of each successful call of the evaluator it wraps.
    private sealed record ReportingEvaluator : WrappingOperator<Evaluation, int>
    {
        public ReportingEvaluator(IOperator<Evaluation, int> childEvaluator, Action<IReadOnlyList<int>> report)
            : base(childEvaluator)
        {
            Report = report;
        }

        public Action<IReadOnlyList<int>> Report { get; init; }

        protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
            ResolutionScope<int, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
        {
            var childOperator = scope.Resolve(ChildOperator);
            return new Executor(childOperator, Report);
        }

        private sealed class Executor(IEvaluationExecutor<int> child, Action<IReadOnlyList<int>> report)
            : EvaluationExecutor<int>
        {
            public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random)
            {
                var result = child.Evaluate(candidates, random);
                report(candidates);
                return result;
            }
        }
    }
}
