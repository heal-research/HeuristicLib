using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.DynamicProblems.Evaluators;

//candidates must be class types
file sealed class DummyGenotype(int val)
{
    public readonly int Value = val;
}

file sealed class DummySearchSpace : ISearchSpace<DummyGenotype>
{
    public bool Contains(DummyGenotype candidate) => true;
}

file sealed class DummyDynamicProblem : DynamicProblem<DummyDynamicProblem, DummyGenotype, DummySearchSpace>
{
    public DummyDynamicProblem(IRandomNumberGenerator env, int epochLength, UpdatePolicy updatePolicy = UpdatePolicy.AfterEachBatchEvaluation)
        : base(SingleObjective.Minimize, new DummySearchSpace(), env, new EvaluationCountSchedule(epochLength), updatePolicy)
    { }

    public bool ScoreEpoch { get; init; }

    /// <summary>How many candidates this problem was asked to score.</summary>
    private long evaluations;
    public long Evaluations => Interlocked.Read(ref evaluations);

    protected override ObjectiveVector Evaluate(DummyGenotype solution, IRandomNumberGenerator random, int epoch)
    {
        Interlocked.Increment(ref evaluations);
        return ScoreEpoch ? epoch : solution.Value;
    }

    protected override void Update() { }
}

file sealed record CountingEvaluator : StatelessEvaluator<DummyGenotype, DummySearchSpace, DummyDynamicProblem>
{
    public int Invocations { get; private set; }
    public int LastBatchSize { get; private set; }
    public IRandomNumberGenerator? LastRandom { get; private set; }

    public override IReadOnlyList<ObjectiveVector> Evaluate(
      IReadOnlyList<DummyGenotype> solutions,
      IRandomNumberGenerator random,
      DummySearchSpace searchSpace,
      DummyDynamicProblem problem)
    {
        Invocations++;
        LastBatchSize = solutions.Count;
        LastRandom = random;

        return problem.Evaluate(solutions, random);
    }
}

file sealed record CallbackEvaluator(Action AfterEvaluation) : StatelessEvaluator<DummyGenotype, DummySearchSpace, DummyDynamicProblem>
{
    public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<DummyGenotype> candidates, IRandomNumberGenerator random, DummySearchSpace searchSpace, DummyDynamicProblem problem)
    {
        var results = problem.Evaluate(candidates, random);
        AfterEvaluation();
        return results;
    }
}

file sealed record DummyGenotypeValueCacheKeySelector : ICacheKeySelector<DummyGenotype, int>
{
    public static DummyGenotypeValueCacheKeySelector Instance { get; } = new();

    public int SelectKey(DummyGenotype candidate) => candidate.Value;
}

file sealed record MisalignedEvaluator(int ReturnedCount) : StatelessEvaluator<DummyGenotype>
{
    public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<DummyGenotype> candidates, IRandomNumberGenerator random) =>
        candidates.Count == 1 ? [new ObjectiveVector(candidates[0].Value)] : Enumerable.Repeat(new ObjectiveVector(99.0), ReturnedCount).ToArray();
}

file readonly record struct DummyMove(int Value) : IMove<DummyGenotype>
{
    public DummyGenotype Apply(DummyGenotype candidate) => new(Value);
}

file sealed class ScoredDynamicProblem()
    : DynamicProblem<ScoredDynamicProblem, DummyGenotype, DummySearchSpace>(
        SingleObjective.Minimize, new DummySearchSpace(), RandomNumberGenerator.Create(0), new EvaluationCountSchedule(1),
        UpdatePolicy.AfterEachBatchEvaluation),
      IScoresMoves<DummyGenotype, DummyMove>
{
    public IReadOnlyList<ObjectiveVector> ScoreMoves(DummyGenotype current, ObjectiveVector quality, IReadOnlyList<DummyMove> moves)
    {
        return [.. moves.Select(static move => new ObjectiveVector(move.Value))];
    }

    protected override ObjectiveVector Evaluate(DummyGenotype candidate, IRandomNumberGenerator random, int epoch) => candidate.Value;

    protected override void Update() { }
}

public class DynamicEvaluationCacheTests
{
    [Fact]
    public void Cache_PassesTheScoresOfNeighborsOnWithoutAdvancingTheEpoch()
    {
        using var problem = new ScoredDynamicProblem();
        var cached = new ProblemEvaluator<DummyGenotype>().CachedPerEpoch();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .Resolve<DummyGenotype, DummySearchSpace, ScoredDynamicProblem>(cached, problem);

        var scores = executor.TryScore(
            Neighbors.FromMoves<DummyGenotype, DummyMove>(new DummyGenotype(5), [new(3), new(8)]), new ObjectiveVector(5),
            TestRandoms.NoRandom);

        scores.ShouldNotBeNull().Select(static score => score[0]).ShouldBe([3, 8]);
        problem.CurrentEpoch.ShouldBe(0);
    }

    [Fact]
    public void Cache_ReturnsTheLeadingCandidatesThatALimitCovers()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 100);
        var cached = new ProblemEvaluator<DummyGenotype>()
            .LimitEvaluations(3, enforceLimitWithinBatch: true)
            .CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(cached, problem);

        DummyGenotype[] candidates = [new(1), new(2), new(1), new(3), new(4), new(2)];
        executor.EvaluateWithinLimit(candidates, TestRandoms.NoRandom).Count.ShouldBe(4);
        executor.EvaluateWithinLimit([new(3), new(1), new(5), new(2)], TestRandoms.NoRandom).Count.ShouldBe(2);
        executor.EvaluateWithinLimit([], TestRandoms.NoRandom).ShouldBeEmpty();
    }

    // Two distinct misses require exactly two scores. Reject both a short and a long batch.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void MisalignedEvaluations_PublishNoEntries(int returnedCount)
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10);
        var cached = new MisalignedEvaluator(returnedCount).CachedPerEpoch();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(cached, problem);
        var first = new DummyGenotype(1);
        var second = new DummyGenotype(2);

        Should.Throw<InvalidOperationException>(() => executor.Evaluate([first, second, first], TestRandoms.NoRandom))
            .Message.ShouldContain("2 distinct cache misses");

        executor.Evaluate([first], TestRandoms.NoRandom).Single()[0].ShouldBe(1);
        executor.Evaluate([second], TestRandoms.NoRandom).Single()[0].ShouldBe(2);
    }

    [Fact]
    public void Cache_RejectsAProblemWithoutTheDynamicInterfaceDuringResolution()
    {
        var problem = new FuncProblem<DummyGenotype, DummySearchSpace>(static candidate => (double)candidate.Value, new DummySearchSpace(), SingleObjective.Minimize);
        var source = new ProblemEvaluator<DummyGenotype>().CachedPerEpoch();
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<DummyGenotype, DummySearchSpace, FuncProblem<DummyGenotype, DummySearchSpace>>(problem);

        scope.TryResolve(source, out var executor, out var reason).ShouldBeFalse();

        executor.ShouldBeNull();
        reason.ShouldContain("DynamicCachingEvaluator<");
        scope.Resolve(new ProblemEvaluator<DummyGenotype>()).ShouldNotBeNull();
    }

    [Fact]
    public void Cache_ReportsTheRunSignatureWhenConstructionBypassesPreflight()
    {
        var problem = new FuncProblem<int, UnrestrictedSearchSpace<int>>(static candidate => (double)candidate, UnrestrictedSearchSpace<int>.Instance, SingleObjective.Minimize);
        IOperator<int> source = new DynamicCachingEvaluator<int, int>(new ProblemEvaluator<int>(), CacheKeySelection<int>.Identity);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, UnrestrictedSearchSpace<int>, FuncProblem<int, UnrestrictedSearchSpace<int>>, PopulationState<int>>(problem);

        // Deliberately bypass preflight to exercise the construction hook's defensive mismatch.
#pragma warning disable HLib0001
        var exception = Should.Throw<InvalidOperationException>(() => source.CreateExecutor(scope));
#pragma warning restore HLib0001

        exception.Message.ShouldBe("DynamicCachingEvaluator<Int32, Int32> is written for ISearchSpace<Int32> with IDynamicProblem<Int32, ISearchSpace<Int32>>, and cannot run over UnrestrictedSearchSpace<Int32> with FuncProblem<Int32, UnrestrictedSearchSpace<Int32>> producing PopulationState<Int32>.");
    }

    [Fact]
    public void Cache_BindsIndependentCachesToEachProblemsEpoch()
    {
        using var firstProblem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        using var secondProblem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        var source = new ProblemEvaluator<DummyGenotype>().CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var first = scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, firstProblem);
        var second = scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, secondProblem);
        first.ShouldNotBeSameAs(second);

        first.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom)[0][0].ShouldBe(0);
        second.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom)[0][0].ShouldBe(0);
        firstProblem.UpdateOnce();
        scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, firstProblem).ShouldBeSameAs(first);
        first.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom)[0][0].ShouldBe(1);
        second.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom)[0][0].ShouldBe(0);
        firstProblem.Evaluations.ShouldBe(2);
        secondProblem.Evaluations.ShouldBe(1);
    }

    [Fact]
    public void Reevaluation_BindsItsEvaluatorAndEpochToEachScopesProblem()
    {
        using var firstProblem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        using var secondProblem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        var source = new ReevaluationInterceptor<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(new ProblemEvaluator<DummyGenotype>());
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var first = scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(source, firstProblem);
        var second = scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(source, secondProblem);
        var state = Population.From([new DummyGenotype(1).ToEvaluated(new ObjectiveVector(99))]).ToPopulationState();

        firstProblem.UpdateOnce();
        first.Transform(state, null, TestRandoms.NoRandom).Population.EvaluatedCandidates.Single().ObjectiveVector[0].ShouldBe(1);
        second.Transform(state, null, TestRandoms.NoRandom).ShouldBeSameAs(state);
        firstProblem.Evaluations.ShouldBe(1);
        secondProblem.Evaluations.ShouldBe(0);
    }

    [Fact]
    public void Reevaluation_WithoutAnEvaluationLeft_KeepsTheOldQuality()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        var evaluator = new ProblemEvaluator<DummyGenotype>().LimitEvaluations(1, enforceLimitWithinBatch: true);
        var source = new ReevaluationInterceptor<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(
            evaluator);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(source, problem);
        var state = Population.From([new DummyGenotype(1).ToEvaluated(99), new DummyGenotype(2).ToEvaluated(98)]).ToPopulationState();

        problem.UpdateOnce();

        executor.Transform(state, null, TestRandoms.NoRandom).Population.EvaluatedCandidates
            .Select(static member => member.ObjectiveVector[0])
            .ShouldBe([1, 98]);
    }

    [Fact]
    public async Task SharedCacheRequestsOnlyOneDeferredUpdatePerEpoch()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000, UpdatePolicy.AfterEachIteration);
        var source = new CountingEvaluator().CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance) with { GraceCount = 1 };
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var first = scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
        var second = scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
        first.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(index => Task.Run(() =>
            (index % 2 == 0 ? first : second).Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom),
            TestContext.Current.CancellationToken)));
        // A miss resets the hit streak but must not rearm an already pending request.
        second.Evaluate([new DummyGenotype(2)], TestRandoms.NoRandom);
        first.Evaluate([new DummyGenotype(2)], TestRandoms.NoRandom);

        problem.CurrentEpoch.ShouldBe(0);
        problem.ApplyPendingUpdates();
        problem.CurrentEpoch.ShouldBe(1);

        first.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        second.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        first.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        problem.ApplyPendingUpdates();
        problem.CurrentEpoch.ShouldBe(2);
        problem.Evaluations.ShouldBe(3L);
    }

    [Fact]
    public async Task SharedConcurrentMissesDoNotPublishResultsAfterAnEpochChange()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        using var scored = new CountdownEvent(2);
        using var release = new ManualResetEventSlim();
        var calls = 0;
        var evaluator = new CallbackEvaluator(() =>
        {
            if (Interlocked.Increment(ref calls) > 2)
                return;
            scored.Signal();
            release.Wait(TimeSpan.FromSeconds(10)).ShouldBeTrue();
        });
        var source = evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        scope.Share(source);
        var first = scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
        var second = scope.CreateChildScope().Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
        var tasks = new[] { first, second }.Select(executor => Task.Run(() =>
            executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom), TestContext.Current.CancellationToken)).ToArray();
        try
        {
            scored.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).ShouldBeTrue();
            problem.UpdateOnce();
        }
        finally
        {
            release.Set();
        }
        (await Task.WhenAll(tasks)).Select(result => result[0][0]).ShouldBe([0.0, 0.0]);
        first.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom)[0][0].ShouldBe(1.0);
        second.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom)[0][0].ShouldBe(1.0);
        calls.ShouldBe(3);
    }

    [Fact]
    public async Task SharedConcurrentHitsHaveCoherentGraceAccounting()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        var evaluator = new CountingEvaluator();
        var source = evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance) with { GraceCount = 20 };
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        scope.Share(source);
        var first = scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
        var second = scope.CreateChildScope().Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
        first.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(() =>
            (i % 2 == 0 ? first : second).Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom), TestContext.Current.CancellationToken)));
        evaluator.Invocations.ShouldBe(1);
        first.Evaluate([new DummyGenotype(2)], TestRandoms.NoRandom);
        problem.CurrentEpoch.ShouldBe(1);
        second.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom)[0][0].ShouldBe(1.0);
        evaluator.Invocations.ShouldBe(3);
    }

    [Fact]
    public void CanceledEmptyBatchAppliesThePendingUpdateWithoutEvaluatingCandidates()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        problem.RequestUpdate();

        var results = problem.Evaluate([], TestRandoms.NoRandom, new CancellationToken(canceled: true));

        results.ShouldBeEmpty();
        problem.CurrentEpoch.ShouldBe(1);
        problem.Evaluations.ShouldBe(0L);
    }

    [Fact]
    public void CanceledBatchLeavesTheUpdateForTheNextEvaluation()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        problem.RequestUpdate();
        var token = new CancellationToken(canceled: true);

        Should.Throw<OperationCanceledException>(() => problem.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom, token))
            .CancellationToken.ShouldBe(token);
        problem.CurrentEpoch.ShouldBe(0);
        problem.Evaluations.ShouldBe(0L);

        problem.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0].ShouldBe(1.0);
        problem.Evaluations.ShouldBe(1L);
    }

    [Fact]
    public void Cache_DeferredUpdateClearsOldEntriesAndSkipsAdmissionWithoutReplaying()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        var evaluator = new CountingEvaluator();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance), problem);
        executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        problem.RequestUpdate();

        var results = executor.Evaluate([new DummyGenotype(1), new DummyGenotype(2), new DummyGenotype(2)], TestRandoms.NoRandom);
        results.Select(result => result[0]).ShouldBe([0.0, 1.0, 1.0]);
        evaluator.Invocations.ShouldBe(2);
        evaluator.LastBatchSize.ShouldBe(1);
        problem.Evaluations.ShouldBe(2L);

        executor.Evaluate([new DummyGenotype(1), new DummyGenotype(2)], TestRandoms.NoRandom)
            .Select(result => result[0]).ShouldBe([1.0, 1.0]);
        evaluator.Invocations.ShouldBe(3);
        evaluator.LastBatchSize.ShouldBe(2);
        executor.Evaluate([new DummyGenotype(1), new DummyGenotype(2)], TestRandoms.NoRandom);
        evaluator.Invocations.ShouldBe(3);
    }

    [Fact]
    public void Cache_BatchSpanningCandidateEpochsIsReturnedButNotAdmitted()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 1, UpdatePolicy.AfterEachEvaluation) { ScoreEpoch = true };
        var evaluator = new CountingEvaluator();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance), problem);

        executor.Evaluate([new DummyGenotype(1), new DummyGenotype(2), new DummyGenotype(2)], TestRandoms.NoRandom)
            .Select(result => result[0]).ShouldBe([0.0, 1.0, 1.0]);
        evaluator.Invocations.ShouldBe(1);
        problem.Evaluations.ShouldBe(2L);
        executor.Evaluate([new DummyGenotype(1), new DummyGenotype(2)], TestRandoms.NoRandom)
            .Select(result => result[0]).ShouldBe([2.0, 3.0]);
        evaluator.Invocations.ShouldBe(2);
        problem.Evaluations.ShouldBe(4L);
    }

    [Fact]
    public void Cache_UpdateAfterScoringDoesNotPublishOldResultsIntoTheNewEpoch()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        var calls = 0;
        var evaluator = new CallbackEvaluator(() => { if (++calls == 1) problem.UpdateOnce(); });
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance), problem);

        executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom).Single()[0].ShouldBe(0.0);
        calls.ShouldBe(1);
        problem.CurrentEpoch.ShouldBe(1);
        executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom).Single()[0].ShouldBe(1.0);
        calls.ShouldBe(2);
        executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom).Single()[0].ShouldBe(1.0);
        calls.ShouldBe(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cache_ChildFailurePreservesOnlyEntriesFromAnUnchangedEpoch(bool updateBeforeFailure)
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        var calls = 0;
        var failure = new InvalidOperationException("evaluation failed");
        var evaluator = new CallbackEvaluator(() =>
        {
            if (++calls != 2)
                return;
            if (updateBeforeFailure)
                problem.UpdateOnce();
            throw failure;
        });
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance), problem);
        executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);

        Should.Throw<InvalidOperationException>(() => executor.Evaluate([new DummyGenotype(2)], TestRandoms.NoRandom)).ShouldBeSameAs(failure);
        calls.ShouldBe(2);
        executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom).Single()[0].ShouldBe(updateBeforeFailure ? 1.0 : 0.0);
        calls.ShouldBe(updateBeforeFailure ? 3 : 2);
        executor.Evaluate([new DummyGenotype(2)], TestRandoms.NoRandom);
        calls.ShouldBe(updateBeforeFailure ? 4 : 3);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(10L)]
    public void Cache_DiscardedScopeReleasesEntriesWhileProblemAndConfigurationRemainAlive(long? sizeLimit)
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var source = new CountingEvaluator().CachedPerEpoch() with { SizeLimit = sizeLimit };
        var (executor, key, result) = CreateDiscardedReferences(source, problem);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        executor.IsAlive.ShouldBeFalse();
        key.IsAlive.ShouldBeFalse();
        result.IsAlive.ShouldBeFalse();
        problem.UpdateOnce();
        GC.KeepAlive(source);
        GC.KeepAlive(problem);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static (WeakReference Executor, WeakReference Key, WeakReference Result) CreateDiscardedReferences(DynamicCachingEvaluator<DummyGenotype, DummyGenotype> source, DummyDynamicProblem problem)
        {
            var executor = ResolutionScope.Create().Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
            var candidate = new DummyGenotype(1);
            var result = executor.Evaluate([candidate], TestRandoms.NoRandom).Single();
            return (new WeakReference(executor), new WeakReference(candidate), new WeakReference(result));
        }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Cache_WithoutAPositiveSizeLimitKeepsNothingBetweenCalls(long sizeLimit)
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var evaluator = new CountingEvaluator();
        var source = evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance) with { SizeLimit = sizeLimit };
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);

        executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);

        evaluator.Invocations.ShouldBe(2);
    }

    [Fact]
    public void Cache_AtItsSizeLimitReplacesTheLeastRecentlyUsedEntry()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var evaluator = new CountingEvaluator();
        var source = evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance) with { SizeLimit = 2 };
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);

        var evaluated = new[] { 1, 2, 1, 3, 1, 3, 2 }.Where(value =>
        {
            var before = evaluator.Invocations;
            executor.Evaluate([new DummyGenotype(value)], TestRandoms.NoRandom);
            return evaluator.Invocations > before;
        }).ToArray();

        evaluated.ShouldBe([1, 2, 3, 2]);
    }

    [Fact]
    public void Cache_EmptyBatchAfterEpochChangeReleasesOldEntries()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var evaluator = new CountingEvaluator();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(evaluator.CachedPerEpoch(), problem);
        var (key, result) = PrimeCache(executor, problem);
        problem.UpdateOnce();
        executor.Evaluate([], TestRandoms.NoRandom).ShouldBeEmpty();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        key.IsAlive.ShouldBeFalse();
        result.IsAlive.ShouldBeFalse();
        evaluator.Invocations.ShouldBe(1);
        GC.KeepAlive(executor);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static (WeakReference Key, WeakReference Result) PrimeCache(IEvaluationExecutor<DummyGenotype> executor, DummyDynamicProblem problem)
        {
            var candidate = new DummyGenotype(1);
            var result = executor.Evaluate([candidate], TestRandoms.NoRandom).Single();
            return (new WeakReference(candidate), new WeakReference(result));
        }
    }

    [Fact]
    public void Cache_PausedStreamRetainsItsBindingAndInvalidatesOnResumption()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        var (stream, child) = CreateStream(problem);
        using (stream)
        {
            stream.MoveNext().ShouldBeTrue();
            stream.Current[0].ShouldBe(0.0);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            child.IsAlive.ShouldBeTrue();
            problem.UpdateOnce();
            stream.MoveNext().ShouldBeTrue();
            stream.Current[0].ShouldBe(1.0);
            ((CountingEvaluator)child.Target!).Invocations.ShouldBe(2);
            stream.MoveNext().ShouldBeFalse();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static (IEnumerator<ObjectiveVector> Stream, WeakReference Child) CreateStream(DummyDynamicProblem problem)
        {
            var evaluator = new CountingEvaluator();
            var executor = ResolutionScope.Create().Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance), problem);
            return (EvaluateTwice(executor).GetEnumerator(), new WeakReference(evaluator));
        }

        static IEnumerable<ObjectiveVector> EvaluateTwice(IEvaluationExecutor<DummyGenotype> executor)
        {
            yield return executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom).Single();
            yield return executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom).Single();
        }
    }

    [Fact]
    public void Cache_GraceRequestRemainsDeferredUntilAMissReachesTheProblem()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000) { ScoreEpoch = true };
        var evaluator = new CountingEvaluator();
        var source = evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance) with { GraceCount = 1 };
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
        executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        executor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        problem.CurrentEpoch.ShouldBe(0);
        evaluator.Invocations.ShouldBe(1);

        executor.Evaluate([new DummyGenotype(2)], TestRandoms.NoRandom).Single()[0].ShouldBe(1.0);
        evaluator.Invocations.ShouldBe(2);
        problem.CurrentEpoch.ShouldBe(1);
        executor.Evaluate([new DummyGenotype(1), new DummyGenotype(2)], TestRandoms.NoRandom)
            .Select(result => result[0]).ShouldBe([1.0, 1.0]);
        evaluator.Invocations.ShouldBe(3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Reevaluation_InitialEpochIsCapturedWhenItsStateIsCreated(int initialEpoch)
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        for (var epoch = 0; epoch < initialEpoch; epoch++)
            problem.UpdateOnce();
        var evaluator = new CountingEvaluator();
        var source = new ReevaluationInterceptor<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(evaluator);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(source, problem);
        var state = Population.From([EvaluatedCandidate.From(new DummyGenotype(1), new ObjectiveVector(99))]).ToPopulationState();

        executor.Transform(state, null, TestRandoms.NoRandom).ShouldBeSameAs(state);
        evaluator.Invocations.ShouldBe(0);
    }

    [Fact]
    public void Reevaluation_SeveralChangesBeforeFirstTransformCauseOneReevaluation()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var evaluator = new CountingEvaluator();
        var source = new ReevaluationInterceptor<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(evaluator);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(source, problem);
        var state = Population.From([EvaluatedCandidate.From(new DummyGenotype(1), new ObjectiveVector(99))]).ToPopulationState();
        for (var epoch = 0; epoch < 3; epoch++)
            problem.UpdateOnce();

        var updated = executor.Transform(state, null, TestRandoms.NoRandom);
        updated.Population.EvaluatedCandidates.Single().ObjectiveVector.ShouldBe(new ObjectiveVector(1));
        executor.Transform(updated, state, TestRandoms.NoRandom).ShouldBeSameAs(updated);
        evaluator.Invocations.ShouldBe(1);
    }

    [Fact]
    public void Reevaluation_DeferredUpdateInsideChildEvaluationRemainsPending()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var evaluator = new CountingEvaluator();
        var source = new ReevaluationInterceptor<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(evaluator);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(source, problem);
        var state = Population.From([EvaluatedCandidate.From(new DummyGenotype(1), new ObjectiveVector(99))]).ToPopulationState();
        problem.UpdateOnce();
        problem.RequestUpdate();

        var first = executor.Transform(state, null, TestRandoms.NoRandom);
        problem.CurrentEpoch.ShouldBe(2);
        evaluator.Invocations.ShouldBe(1);
        var second = executor.Transform(first, state, TestRandoms.NoRandom);
        evaluator.Invocations.ShouldBe(2);
        executor.Transform(second, first, TestRandoms.NoRandom).ShouldBeSameAs(second);
        evaluator.Invocations.ShouldBe(2);
    }

    [Fact]
    public void Reevaluation_UpdateAfterChildScoresRemainsPending()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var calls = 0;
        var evaluator = new CallbackEvaluator(() => { if (++calls == 1) problem.UpdateOnce(); });
        var source = new ReevaluationInterceptor<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(evaluator);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(source, problem);
        var state = Population.From([EvaluatedCandidate.From(new DummyGenotype(1), new ObjectiveVector(99))]).ToPopulationState();
        problem.UpdateOnce();

        var first = executor.Transform(state, null, TestRandoms.NoRandom);
        problem.CurrentEpoch.ShouldBe(2);
        var second = executor.Transform(first, state, TestRandoms.NoRandom);
        calls.ShouldBe(2);
        executor.Transform(second, first, TestRandoms.NoRandom).ShouldBeSameAs(second);
        calls.ShouldBe(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reevaluation_FailureConsumesItsRequestButPreservesANewerEpoch(bool updateBeforeFailure)
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var calls = 0;
        var failure = new InvalidOperationException("reevaluation failed");
        var evaluator = new CallbackEvaluator(() =>
        {
            if (++calls != 1)
                return;
            if (updateBeforeFailure)
                problem.UpdateOnce();
            throw failure;
        });
        var source = new ReevaluationInterceptor<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(evaluator);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(source, problem);
        var state = Population.From([EvaluatedCandidate.From(new DummyGenotype(1), new ObjectiveVector(99))]).ToPopulationState();
        problem.UpdateOnce();

        Should.Throw<InvalidOperationException>(() => executor.Transform(state, null, TestRandoms.NoRandom)).ShouldBeSameAs(failure);
        var result = executor.Transform(state, null, TestRandoms.NoRandom);
        if (updateBeforeFailure)
        {
            result.Population.EvaluatedCandidates.Single().ObjectiveVector.ShouldBe(new ObjectiveVector(1));
            calls.ShouldBe(2);
        }
        else
        {
            result.ShouldBeSameAs(state);
            calls.ShouldBe(1);
        }
        executor.Transform(result, state, TestRandoms.NoRandom).ShouldBeSameAs(result);
        calls.ShouldBe(updateBeforeFailure ? 2 : 1);
    }

    [Fact]
    public void Reevaluation_DiscardedScopeReleasesExecutorAndChild()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var (executor, child) = CreateDiscardedReferences(problem);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        executor.IsAlive.ShouldBeFalse();
        child.IsAlive.ShouldBeFalse();

        problem.UpdateOnce();
        GC.KeepAlive(problem);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static (WeakReference Executor, WeakReference Child) CreateDiscardedReferences(DummyDynamicProblem problem)
        {
            var evaluator = new CountingEvaluator();
            var source = new ReevaluationInterceptor<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(evaluator);
            var executor = ResolutionScope.Create().Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(source, problem);
            return (new WeakReference(executor), new WeakReference(evaluator));
        }
    }

    [Fact]
    public void GraceCount_CountsRepeatedCachedCandidatesAndStartsFreshAfterEpochChange()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var evaluator = new CountingEvaluator();
        var source = evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance) with { GraceCount = 3 };
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
        var candidate = new DummyGenotype(1);

        for (var epoch = 0; epoch < 2; epoch++)
        {
            executor.Evaluate([candidate], TestRandoms.NoRandom);
            executor.Evaluate([candidate, candidate], TestRandoms.NoRandom);
            problem.ApplyPendingUpdates();
            problem.CurrentEpoch.ShouldBe(epoch);

            executor.Evaluate([candidate], TestRandoms.NoRandom);
            evaluator.Invocations.ShouldBe(epoch + 1);
            problem.Evaluations.ShouldBe(epoch + 1L);
            problem.ApplyPendingUpdates();
            problem.CurrentEpoch.ShouldBe(epoch + 1);
        }
    }

    [Fact]
    public void GraceCount_MixedBatchWithRepeatedMissesResetsHitStreak()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var evaluator = new CountingEvaluator();
        var source = evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance) with { GraceCount = 3 };
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
        var cached = new DummyGenotype(1);
        var uncached = new DummyGenotype(2);
        executor.Evaluate([cached], TestRandoms.NoRandom);
        executor.Evaluate([cached, cached], TestRandoms.NoRandom);

        var results = executor.Evaluate([cached, uncached, uncached], TestRandoms.NoRandom);
        results.Select(result => result[0]).ShouldBe([1.0, 2.0, 2.0]);
        evaluator.Invocations.ShouldBe(2);
        evaluator.LastBatchSize.ShouldBe(1);

        executor.Evaluate([cached, uncached], TestRandoms.NoRandom);
        problem.ApplyPendingUpdates();
        problem.CurrentEpoch.ShouldBe(0);
        executor.Evaluate([uncached], TestRandoms.NoRandom);
        evaluator.Invocations.ShouldBe(2);
        problem.Evaluations.ShouldBe(2L);
        problem.ApplyPendingUpdates();
        problem.CurrentEpoch.ShouldBe(1);
    }

    [Fact]
    public void CacheSharing_SharedEvaluatorKeepsEntriesAcrossUsesAndEpochs()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var evaluator = new CountingEvaluator();
        var source = evaluator.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance).Counting(evaluator, out var counter);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var calls = scope.Results.Result(counter);
        scope.Share(source);
        var outer = scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
        var inner = scope.CreateChildScope().Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);

        outer.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        inner.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        evaluator.Invocations.ShouldBe(1);
        calls.CurrentCount.ShouldBe(1);
        inner.Evaluate([new DummyGenotype(2)], TestRandoms.NoRandom);
        outer.Evaluate([new DummyGenotype(2)], TestRandoms.NoRandom);
        evaluator.Invocations.ShouldBe(2);
        calls.CurrentCount.ShouldBe(2);

        ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem)
            .Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        evaluator.Invocations.ShouldBe(3);
        problem.UpdateOnce();
        inner.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        outer.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        evaluator.Invocations.ShouldBe(4);
        calls.CurrentCount.ShouldBe(3);
    }

    [Fact]
    public void RelativeQualityRebinding_KeepsAPrivateBestKnownReferencePerEpoch()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var evaluator = new CountingEvaluator();
        var references = 0;
        var provider = new FuncBestKnownObjectiveProvider<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(_ => { references++; return new ObjectiveVector(2); });
        var source = new DynamicRelativeQualityEvaluator<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(evaluator, provider);
        var root = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var outer = root.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem);
        var observing = source.Counting(evaluator, out var counter);
        var calls = root.Results.Result(counter);
        var child = root.CreateChildScope();
        var inner = child.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(observing, problem);

        outer.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        inner.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        references.ShouldBe(2);
        ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, problem)
            .Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        references.ShouldBe(3);
        problem.UpdateOnce();
        inner.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        outer.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        references.ShouldBe(5);
        calls.CurrentCount.ShouldBe(2);
    }

    [Fact]
    public void RelativeQualityBinding_KeepsStatePerProblemAndSurvivesMutableInstanceUpdates()
    {
        using var firstProblem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        using var secondProblem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var references = new List<(DummyDynamicProblem Problem, int Epoch)>();
        var provider = new FuncBestKnownObjectiveProvider<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(problem =>
        {
            references.Add((problem, problem.CurrentEpoch));
            return new ObjectiveVector(problem.CurrentEpoch + 1);
        });
        var source = new DynamicRelativeQualityEvaluator<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(new CountingEvaluator(), provider);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var first = scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, firstProblem);
        var second = scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, secondProblem);
        first.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        second.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);

        firstProblem.UpdateOnce();
        scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(source, firstProblem).ShouldBeSameAs(first);
        first.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        second.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);

        references.ShouldBe([(firstProblem, 0), (secondProblem, 0), (firstProblem, 1)]);
    }

    [Fact]
    public void ReevaluationRebinding_EachExecutorConsumesTheEpochIndependently()
    {
        using var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var evaluator = new CountingEvaluator();
        var source = new ReevaluationInterceptor<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(evaluator);
        var root = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var outer = root.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(source, problem);
        var independent = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(source, problem);
        var observing = source.Counting(evaluator, out var counter);
        var calls = root.Results.Result(counter);
        var child = root.CreateChildScope();
        var inner = child.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(observing, problem);
        var state = Population.From([EvaluatedCandidate.From(new DummyGenotype(1), new ObjectiveVector(99))]).ToPopulationState();
        inner.Transform(state, null, TestRandoms.NoRandom).ShouldBeSameAs(state);

        problem.UpdateOnce();
        inner.Transform(state, null, TestRandoms.NoRandom).Population.EvaluatedCandidates.Single().ObjectiveVector.ShouldBe(new ObjectiveVector(1));
        outer.Transform(state, null, TestRandoms.NoRandom).ShouldNotBeSameAs(state);
        independent.Transform(state, null, TestRandoms.NoRandom).Population.EvaluatedCandidates.Single().ObjectiveVector.ShouldBe(new ObjectiveVector(1));
        evaluator.Invocations.ShouldBe(3);
        calls.CurrentCount.ShouldBe(1);
        problem.UpdateOnce();
        outer.Transform(state, null, TestRandoms.NoRandom);
        inner.Transform(state, null, TestRandoms.NoRandom).ShouldNotBeSameAs(state);
        evaluator.Invocations.ShouldBe(5);
        calls.CurrentCount.ShouldBe(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DynamicEpochConsumers_DoNotRetainExecutionOrChild(bool useReevaluationInterceptor)
    {
        var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var (executor, child) = CreateWeakExecutorReferences(problem, useReevaluationInterceptor);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        executor.IsAlive.ShouldBeFalse();
        child.IsAlive.ShouldBeFalse();
        problem.UpdateOnce();
        GC.KeepAlive(problem);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static (WeakReference Executor, WeakReference Child) CreateWeakExecutorReferences(DummyDynamicProblem problem, bool useReevaluationInterceptor)
        {
            var child = new CountingEvaluator();
            var scope = ResolutionScope.Create();
            object executor = useReevaluationInterceptor
                ? scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(
                    new ReevaluationInterceptor<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(child), problem)
                : scope.Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(child.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance), problem);

            return (new WeakReference(executor), new WeakReference(child));
        }
    }

    [Fact]
    public void ReevaluationInterceptor_UsesProvidedIterationRandomAfterEpochChange()
    {
        var problem = new DummyDynamicProblem(RandomNumberGenerator.Create(0), 10_000);
        var evaluator = new CountingEvaluator();
        var interceptor = new ReevaluationInterceptor<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(evaluator);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem, PopulationState<DummyGenotype>>(interceptor, problem);
        var candidate = new DummyGenotype(1);
        var state = Population.From([EvaluatedCandidate.From(candidate, new ObjectiveVector(99.0))]).ToPopulationState();
        var random = RandomNumberGenerator.Create(1);

        problem.UpdateOnce();
        var result = executor.Transform(state, previousState: null, random);

        evaluator.LastRandom.ShouldBeSameAs(random);
        result.Population.EvaluatedCandidates.Single().ObjectiveVector.ShouldBe(new ObjectiveVector(1.0));
    }

    [Fact]
    public void DeduplicatesWithinBatch_EvaluatesOnce()
    {
        var env = RandomNumberGenerator.Create(0);
        var problem = new DummyDynamicProblem(env, 10_000); // avoid boundary
        var inner = new CountingEvaluator();

        var cached = inner.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance);

        var res = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(cached, problem).Evaluate(
          [new DummyGenotype(1), new DummyGenotype(1), new DummyGenotype(1)],
          TestRandoms.NoRandom);

        inner.Invocations.ShouldBe(1);
        inner.LastBatchSize.ShouldBe(1);
        res.Select(v => v[0]).ToArray().ShouldBe([1.0, 1.0, 1.0]);

        // Only one real evaluation => one tick
        problem.Evaluations.ShouldBe(1L);
        problem.ApplyPendingUpdates();
        problem.CurrentEpoch.ShouldBe(0); // nothing was pending, so nothing advanced
    }

    [Fact]
    public void CachesAcrossBatches_NoReevaluation_NoTick()
    {
        var env = RandomNumberGenerator.Create(0);
        var problem = new DummyDynamicProblem(env, 10_000); // avoid boundary
        var inner = new CountingEvaluator();

        var cached = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(inner.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance), problem);

        _ = cached.Evaluate([new DummyGenotype(1), new DummyGenotype(2)], TestRandoms.NoRandom);
        inner.Invocations.ShouldBe(1);
        problem.Evaluations.ShouldBe(2L);

        // Fully cached => inner evaluator not called => no ticking
        _ = cached.Evaluate([new DummyGenotype(2), new DummyGenotype(1)], TestRandoms.NoRandom);
        inner.Invocations.ShouldBe(1);
        problem.Evaluations.ShouldBe(2L);
    }

    [Fact]
    public void EpochBoundary_ClearsCache_ThenRequiresReevaluation()
    {
        var env = RandomNumberGenerator.Create(0);

        var problem = new DummyDynamicProblem(env, 2); // boundary every 2 evals
        var inner = new CountingEvaluator();

        var cached = inner.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance);
        var cachedExecutor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(cached, problem);

        // Evaluate two distinct keys -> 2 evaluations -> should hit boundary and schedule an epoch change
        _ = cachedExecutor.Evaluate([new DummyGenotype(1), new DummyGenotype(2)], TestRandoms.NoRandom);
        inner.Invocations.ShouldBe(1);
        problem.Evaluations.ShouldBe(2L);

        // Apply the pending epoch change; the next evaluation invalidates the old cache.
        problem.ApplyPendingUpdates();

        problem.CurrentEpoch.ShouldBe(1); // an epoch was pending, so applying it advanced the environment

        // Previously cached: now must be reevaluated
        _ = cachedExecutor.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        inner.Invocations.ShouldBe(2);
    }

    [Fact]
    public void GraceCount_Reached_AdvancesEpoch_WithoutTicking()
    {
        var env = RandomNumberGenerator.Create(0);
        var problem = new DummyDynamicProblem(env, 10_000); // avoid natural boundary
        var inner = new CountingEvaluator();

        var cached = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(inner.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance) with { GraceCount = 3 }, problem);

        // Prime cache (causes 1 tick)
        var dummyGenotype = new DummyGenotype(1);
        _ = cached.Evaluate([dummyGenotype], TestRandoms.NoRandom);
        inner.Invocations.ShouldBe(1);
        problem.Evaluations.ShouldBe(1L);
        problem.CurrentEpoch.ShouldBe(0);

        // Now do 3 cached batches => no ticking, but should force AdvanceEpoch
        _ = cached.Evaluate([dummyGenotype], TestRandoms.NoRandom);
        problem.Evaluations.ShouldBe(1L); // still 1 => proves no ticking on cache hit
        _ = cached.Evaluate([dummyGenotype], TestRandoms.NoRandom);
        problem.Evaluations.ShouldBe(1L); // still 1 => proves no ticking on cache hit
        _ = cached.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);

        problem.Evaluations.ShouldBe(1L); // the cached batches evaluated nothing

        // resolve -> epoch changes -> cache cleared
        problem.ApplyPendingUpdates();

        problem.CurrentEpoch.ShouldBe(1);

        // After clear, it must reevaluate
        _ = cached.Evaluate([dummyGenotype], TestRandoms.NoRandom);
        inner.Invocations.ShouldBe(2);
    }

    [Fact]
    public void HitStreakResets_WhenUncachedAppears()
    {
        var env = RandomNumberGenerator.Create(0);
        var problem = new DummyDynamicProblem(env, 10_000); // avoid natural boundary
        var inner = new CountingEvaluator();

        var cached = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(inner.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance) with { GraceCount = 3 }, problem);

        // Prime cache
        _ = cached.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        problem.Evaluations.ShouldBe(1L);

        // Two cached hits => hitCount=2
        _ = cached.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        _ = cached.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        problem.Evaluations.ShouldBe(1L);

        // Uncached appears => tick increases and hitCount resets
        _ = cached.Evaluate([new DummyGenotype(2)], TestRandoms.NoRandom);
        problem.Evaluations.ShouldBe(2L);

        // Another cached hit should not advance epoch (only 1 since reset)
        _ = cached.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        problem.Evaluations.ShouldBe(2L);

        problem.ApplyPendingUpdates();
        problem.CurrentEpoch.ShouldBe(0); // nothing was pending, so nothing advanced
    }

    [Fact]
    public void EmptyBatch_DoesNothing()
    {
        var env = RandomNumberGenerator.Create(0);
        var problem = new DummyDynamicProblem(env, 10_000);
        var inner = new CountingEvaluator();

        var cached = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(inner.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance) with { GraceCount = 1 }, problem);

        var epochBefore = problem.CurrentEpoch;
        var evaluationsBefore = problem.Evaluations;

        var res = cached.Evaluate([], TestRandoms.NoRandom);

        res.ShouldBeEmpty();
        inner.Invocations.ShouldBe(0);
        problem.Evaluations.ShouldBe(evaluationsBefore);

        problem.ApplyPendingUpdates();
        problem.CurrentEpoch.ShouldBe(epochBefore); // nothing was pending, so nothing advanced
    }

    [Fact]
    public void AdvanceEpoch_JumpsTicksToNextEpochBoundary()
    {
        var env = RandomNumberGenerator.Create(0);
        var problem = new DummyDynamicProblem(env, 10_000);
        var inner = new CountingEvaluator();
        var cached = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<DummyGenotype, DummySearchSpace, DummyDynamicProblem>(inner.CachedPerEpoch(DummyGenotypeValueCacheKeySelector.Instance) with { GraceCount = 1 }, problem);

        // prime cache -> ticks=1
        _ = cached.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);
        problem.Evaluations.ShouldBe(1L);

        // next fully cached batch triggers AdvanceEpoch immediately (GraceCount=1)
        _ = cached.Evaluate([new DummyGenotype(1)], TestRandoms.NoRandom);

        problem.Evaluations.ShouldBe(1L); // the cached batch evaluated nothing

        problem.ApplyPendingUpdates();
        problem.CurrentEpoch.ShouldBe(1); // and forced exactly one epoch
    }
}
