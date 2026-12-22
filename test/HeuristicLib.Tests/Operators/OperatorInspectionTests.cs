using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators;

public class OperatorInspectionTests
{
    [Theory]
    [InlineData(OperatorCountMetric.Invocations, 4)]
    [InlineData(OperatorCountMetric.Candidates, 7)]
    public void CountingMutator_NewExecutorsShareOnlyTheCounterOfTheirRun(OperatorCountMetric metric, int sharedCount)
    {
        var preparations = 0;
        var counter = new Counter();
        var observedCalls = new Counter();
        var leaf = new AdvancingMutator(() => preparations++);
        var source = leaf.Counted(counter, metric);
        var random = RandomNumberGenerator.Create(1);
        var parent = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var outer = parent.ResolveMutator(source);
        outer.Mutate([0, 0], random).ShouldBe([1, 1]);

        var child = parent.CreateChildScope();
        var inner = child.ResolveMutator(source.Substitute(leaf.Invocations.Counting(observedCalls)));
        inner.ShouldNotBeSameAs(outer);
        inner.Mutate([0], random).ShouldBe([1]);
        outer.Mutate([0, 0, 0], random).ShouldBe([2, 2, 2]);
        inner.Mutate([0], random).ShouldBe([2]);

        parent.Results.Result(counter).CurrentCount.ShouldBe(sharedCount);
        parent.Results.Result(observedCalls).CurrentCount.ShouldBe(2);
        preparations.ShouldBe(2);

        var independentScope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var independent = independentScope.ResolveMutator(source);
        independent.Mutate([0], random).ShouldBe([1]);
        parent.Results.Result(counter).CurrentCount.ShouldBe(sharedCount);
        independentScope.Results.Result(counter).CurrentCount.ShouldBe(1);
        parent.Results.Result(observedCalls).CurrentCount.ShouldBe(2);
        preparations.ShouldBe(3);
    }

    // A child scope builds new executors, which add to the one duration of the run. An independent run has its own.
    [Fact]
    public void TimedMutator_NewExecutorsShareOnlyTheDurationOfTheirRun()
    {
        var preparations = 0;
        var observedCalls = new Counter();
        var timeProvider = new AdvancingTimeProvider(TimeSpan.FromSeconds(3));
        var duration = new Duration();
        var leaf = new AdvancingMutator(() => preparations++);
        var source = leaf.Timed(duration);
        var random = RandomNumberGenerator.Create(1);
        var parent = ResolutionScope.Create(timeProvider, TestContext.Current.CancellationToken);
        var measured = parent.Results.Result(duration);
        var outer = parent.ResolveMutator(source);
        measured.CurrentDuration.ShouldBe(TimeSpan.Zero);
        outer.Mutate([0], random).ShouldBe([1]);
        measured.CurrentDuration.ShouldBe(TimeSpan.FromSeconds(3));

        var child = parent.CreateChildScope();
        var inner = child.ResolveMutator(source.Substitute(leaf.Invocations.Counting(observedCalls)));
        inner.ShouldNotBeSameAs(outer);
        measured.CurrentDuration.ShouldBe(TimeSpan.FromSeconds(3));
        inner.Mutate([0], random).ShouldBe([1]);
        measured.CurrentDuration.ShouldBe(TimeSpan.FromSeconds(6));
        outer.Mutate([0], random).ShouldBe([2]);
        inner.Mutate([0], random).ShouldBe([2]);

        measured.CurrentDuration.ShouldBe(TimeSpan.FromSeconds(12));
        parent.Results.Result(observedCalls).CurrentCount.ShouldBe(2);
        preparations.ShouldBe(2);

        var independentScope = ResolutionScope.Create(timeProvider, TestContext.Current.CancellationToken);
        var independent = independentScope.ResolveMutator(source);
        independent.Mutate([0], random).ShouldBe([1]);
        measured.CurrentDuration.ShouldBe(TimeSpan.FromSeconds(12));
        independentScope.Results.Result(duration).CurrentDuration.ShouldBe(TimeSpan.FromSeconds(3));
        parent.Results.Result(observedCalls).CurrentCount.ShouldBe(2);
        preparations.ShouldBe(3);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TimedMutator_PropagatesTheOperationOrTimerFailure(bool failOperation, bool failTimer)
    {
        var operationFailure = new InvalidOperationException("operation");
        var timerFailure = new InvalidOperationException("timer");
        var calls = 0;
        var timestamps = 0;
        var source = new CallbackMutator((parents, _, _, _) =>
        {
            calls++;
            return failOperation ? throw operationFailure : parents;
        });
        var time = new CallbackTimeProvider(() => ++timestamps == 2 && failTimer ? throw timerFailure : timestamps);
        var duration = new Duration();
        var scope = ResolutionScope.Create(time, TestContext.Current.CancellationToken);
        var executor = scope.ResolveMutator(source.Timed(duration));

        var failure = Record.Exception(() => executor.Mutate([1], RandomNumberGenerator.Create(1)));

        // A timer failure while recording is thrown from finally and therefore replaces an operation failure.
        failure.ShouldBeSameAs(failTimer ? timerFailure : operationFailure);
        calls.ShouldBe(1);
        timestamps.ShouldBe(2);
    }

    [Fact]
    public void TimedMutator_WhenStartingTheTimerFails_DoesNotCallTheOperationOrFinishTheTimer()
    {
        var failure = new InvalidOperationException("timer start");
        var calls = 0;
        var timestamps = 0;
        var source = new CallbackMutator((parents, _, _, _) => { calls++; return parents; });
        var time = new CallbackTimeProvider(() => { timestamps++; throw failure; });
        var duration = new Duration();
        var scope = ResolutionScope.Create(time, TestContext.Current.CancellationToken);
        var executor = scope.ResolveMutator(source.Timed(duration));

        Record.Exception(() => executor.Mutate([1], RandomNumberGenerator.Create(1)))
            .ShouldBeSameAs(failure);

        calls.ShouldBe(0);
        timestamps.ShouldBe(1);
        scope.Results.Result(duration).CurrentDuration.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void NestedTimedMutators_ForwardTheSameInvocationDataAndInvokeTheChildMutatorOnce()
    {
        var calls = 0;
        IReadOnlyList<int> parents = [1, 2, 3];
        var random = RandomNumberGenerator.Create(1);
        var problem = CreateProblem();
        var timeProvider = new AdvancingTimeProvider(TimeSpan.FromSeconds(3));
        var innerDuration = new Duration();
        var outerDuration = new Duration();
        var childMutator = new CallbackMutator((actualParents, actualRandom, actualSearchSpace, actualProblem) =>
        {
            calls++;
            actualParents.ShouldBeSameAs(parents);
            actualRandom.ShouldBeSameAs(random);
            actualSearchSpace.ShouldBeSameAs(problem.SearchSpace);
            actualProblem.ShouldBeSameAs(problem);
            return actualParents;
        });
        var scope = ResolutionScope.Create(timeProvider, TestContext.Current.CancellationToken);
        var executor = scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(childMutator.Timed(innerDuration).Timed(outerDuration), problem);

        var result = executor.Mutate(parents, random);

        result.ShouldBeSameAs(parents);
        calls.ShouldBe(1);
        scope.Results.Result(innerDuration).CurrentDuration.ShouldBe(TimeSpan.FromSeconds(3));
        scope.Results.Result(outerDuration).CurrentDuration.ShouldBe(TimeSpan.FromSeconds(9));
    }

    [Fact]
    public void NestedTimedMutators_RecordEveryDurationWhenTheChildMutatorThrows()
    {
        var calls = 0;
        var problem = CreateProblem();
        var timeProvider = new AdvancingTimeProvider(TimeSpan.FromSeconds(3));
        var innerDuration = new Duration();
        var outerDuration = new Duration();
        var childMutator = new CallbackMutator((_, _, _, _) =>
        {
            calls++;
            throw new InvalidOperationException();
        });
        var scope = ResolutionScope.Create(timeProvider, TestContext.Current.CancellationToken);
        var executor = scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(childMutator.Timed(innerDuration).Timed(outerDuration), problem);

        Should.Throw<InvalidOperationException>(() =>
            executor.Mutate([1], RandomNumberGenerator.Create(1)));

        calls.ShouldBe(1);
        scope.Results.Result(innerDuration).CurrentDuration.ShouldBe(TimeSpan.FromSeconds(3));
        scope.Results.Result(outerDuration).CurrentDuration.ShouldBe(TimeSpan.FromSeconds(9));
    }

    private static FuncProblem<int, DummySearchSpace<int>> CreateProblem()
    {
        return FuncProblem.Create(
            evaluateFunc: static (int candidate) => candidate,
            encoding: DummySearchSpace<int>.Instance,
            objective: SingleObjective.Minimize);
    }

    private delegate IReadOnlyList<int> MutateCallback(
        IReadOnlyList<int> parents,
        IRandomNumberGenerator random,
        DummySearchSpace<int> searchSpace,
        FuncProblem<int, DummySearchSpace<int>> problem);

    private sealed record CallbackMutator(MutateCallback callback)
        : Mutator<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>
    {
        protected override IMutationExecutor<int> CreateExecutor<TSearchState>(ResolutionScope<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, TSearchState> scope) =>
            new Executor(callback, scope.Problem);

        private sealed class Executor(MutateCallback callback, FuncProblem<int, DummySearchSpace<int>> problem)
            : MutationExecutor<int>
        {
            private readonly DummySearchSpace<int> searchSpace = problem.SearchSpace;

            public override IReadOnlyList<int> Mutate(
                IReadOnlyList<int> parents, IRandomNumberGenerator random) =>
                callback(parents, random, searchSpace, problem);
        }
    }

    private sealed record AdvancingMutator(Action Prepare) : Mutator<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>
    {

        protected override IMutationExecutor<int> CreateExecutor<TRunSearchState>(ResolutionScope<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, TRunSearchState> scope)
        {
            Prepare();
            return new Executor();
        }

        private sealed class Executor
            : MutationExecutor<int>
        {
            private int invocations;

            public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random)
            {
                var call = ++invocations;
                return parents.Select(parent => parent + call).ToArray();
            }
        }
    }

    private sealed class CallbackTimeProvider(Func<long> timestamp) : TimeProvider
    {
        public override long GetTimestamp() => timestamp();
    }

    private sealed class AdvancingTimeProvider(TimeSpan step) : TimeProvider
    {
        private long timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            var current = timestamp;
            timestamp += step.Ticks;
            return current;
        }
    }
}

file static class OperatorResolution
{
    private static readonly FuncProblem<int, DummySearchSpace<int>> Problem =
        FuncProblem.Create(static (int x) => x, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

    extension(ResolutionScope scope)
    {
        public IMutationExecutor<int> ResolveMutator(IOperator<Mutation, int> mutator) =>
            scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(mutator, Problem);
    }
}
