using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.Tests.ExecutionInfrastructure.OperatorFoundation.Fixtures.Authoring;

namespace HEAL.HeuristicLib.Tests.ExecutionInfrastructure.OperatorFoundation;

public sealed class OperatorLifecycleTests
{
    private static readonly TestFunctionProblem Problem = new(new SphereFunction(1));
    private static readonly RealVector[] Input = [new(2.0)];

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowFailure(Exception failure) => throw failure;

    private static ResolutionScope<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem> Typed(ResolutionScope scope) =>
        scope.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(Problem);

    private static void InvokeOperation(IMutationExecutor<RealVector> operation) =>
        operation.Mutate(Input, RandomNumberGenerator.Create(4));

    private static IMutationExecutor<RealVector> ResolveWithLifecycle(Probe probe)
    {
        return Typed(ResolutionScope.Create()).Resolve(new Lifecycle<Mutation>(new ProbeMutation(probe), probe));
    }

    [Fact]
    public void SuccessfulInvocation_RunsTheChildAndCleanupOnce()
    {
        var probe = new Probe();
        var operation = ResolveWithLifecycle(probe);

        InvokeOperation(operation);

        probe.Events.ShouldBe(["enter:1", "child", "success:1", "finally:1"]);
        probe.ChildCalls.ShouldBe(1);
        probe.SuccessCalls.ShouldBe(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChildFailure_PropagatesTheOriginalExceptionAndRunsCleanupOnce(bool cancellation)
    {
        Exception failure = cancellation
            ? new OperationCanceledException("child cancellation")
            : new InvalidOperationException("child failure");
        var probe = new Probe { ChildFailure = failure };
        var operation = ResolveWithLifecycle(probe);

        var observed = Record.Exception(() => InvokeOperation(operation));

        observed.ShouldBeSameAs(failure);
        failure.StackTrace.ShouldNotBeNull().ShouldContain(nameof(ThrowFailure));
        probe.Events.ShouldBe(["enter:1", "child", "fault:1", "finally:1"]);
        probe.ChildCalls.ShouldBe(1);
        probe.SuccessCalls.ShouldBe(0);
    }

    [Fact]
    public void EntryFailure_InvokesNeitherTheChildNorCleanup()
    {
        var entryFailure = new InvalidOperationException("enter failure");
        var entry = new Probe { EntryFailure = entryFailure };
        var operation = ResolveWithLifecycle(entry);

        Should.Throw<InvalidOperationException>(() => InvokeOperation(operation)).ShouldBeSameAs(entryFailure);
        entry.Events.ShouldBe(["enter:1"]);
        entry.ChildCalls.ShouldBe(0);
    }

    [Fact]
    public void AggregateChildFailure_PropagatesWithoutFlattening()
    {
        var nestedFailure = new AggregateException(new InvalidOperationException("inner a"), new InvalidOperationException("inner b"));
        var operation = ResolveWithLifecycle(new Probe { ChildFailure = nestedFailure });

        Should.Throw<AggregateException>(() => InvokeOperation(operation)).ShouldBeSameAs(nestedFailure);
    }

    [Fact]
    public void NestedInvocations_KeepSeparateInvocationData()
    {
        var probe = new Probe();
        var operation = ResolveWithLifecycle(probe);
        var entered = false;
        probe.ChildAction = () =>
        {
            if (entered)
                return;
            entered = true;
            InvokeOperation(operation);
        };
        InvokeOperation(operation);
        probe.Events.ShouldBe(["enter:1", "child", "enter:2", "child", "success:2", "finally:2", "success:1", "finally:1"]);
    }

    [Fact]
    public void WrappersForDifferentOperationsAndStateViews_ShareTheUnderlyingExecutor()
    {
        var probe = new Probe();
        var source = new SharedOperations(new ProbeLog());
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var mutation = Typed(scope).Resolve(new Lifecycle<Mutation>(source, probe));
        var control = Typed(scope).Resolve((IOperator<Mutation, RealVector>)source).ShouldBeAssignableTo<ILiveValue>();
        control.Value = 14;
        mutation.Mutate(Input, RandomNumberGenerator.Create(1))[0][0].ShouldBe(14.0);
        _ = Typed(scope).Resolve(new Lifecycle<Evaluation>(source, probe)).Evaluate([Input[0], Input[0]], RandomNumberGenerator.Create(1));
        Typed(scope).Resolve(new Lifecycle<Checksum>(source, probe)).Read(RandomNumberGenerator.Create(1)).ShouldBe(14);
        var broad = scope.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, ISearchState>(Problem);
        var narrow = scope.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, ProbeState>(Problem);
        _ = broad.Resolve(new Lifecycle<Termination>(source, probe)).IsTerminalState(new ProbeState(), RandomNumberGenerator.Create(0));
        _ = narrow.Resolve(new Lifecycle<Termination>(source, probe).Named("term")).IsTerminalState(new ProbeState(), RandomNumberGenerator.Create(0));
        probe.Wraps.ShouldBe(5);
        source.Log.Constructions.ShouldBe(1);
        probe.Work.ShouldBe([1, 2, 0, 0, 0]);
        probe.SuccessCalls.ShouldBe(5);
    }

    [Fact]
    public void WrappedInterception_ReturnsTheExactStateAndReportsNoCandidateWork()
    {
        var probe = new Probe();
        var interceptor = new IdentityInterceptor(new ProbeLog());
        var state = new ProbeState();
        var scoped = ResolutionScope.Create(TestContext.Current.CancellationToken).For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, ProbeState>(Problem);
        var operation = scoped.Resolve(new Lifecycle<Interception<ProbeState>>(interceptor, probe));

        var result = operation.Transform(state, null, RandomNumberGenerator.Create(1));

        result.ShouldBeSameAs(state);
        probe.Work.ShouldBe([0]);
        probe.SuccessCalls.ShouldBe(1);
    }

    [Fact]
    public void Duration_AccumulatesElapsedTimeAcrossSuccessFailureAndCancellation()
    {
        var clock = new ManualClock();
        var timed = new Duration();
        var probe = new Probe { ChildAction = () => clock.Advance(17) };
        var source = new ProbeMutation(probe);
        var operationScope = ResolutionScope.Create(clock, TestContext.Current.CancellationToken);
        var operation = Typed(operationScope).Resolve(source.Timed(timed));
        var duration = operationScope.Results.Result(timed);
        InvokeOperation(operation);
        duration.CurrentDuration.Ticks.ShouldBe(17);
        clock.Reads.ShouldBe(2);

        var failure = new InvalidOperationException("timed failure");
        probe.ChildFailure = failure;
        Should.Throw<InvalidOperationException>(() => InvokeOperation(operation)).ShouldBeSameAs(failure);
        duration.CurrentDuration.Ticks.ShouldBe(34);

        var cancellation = new OperationCanceledException("timed cancellation");
        probe.ChildFailure = cancellation;
        Should.Throw<OperationCanceledException>(() => InvokeOperation(operation)).ShouldBeSameAs(cancellation);
        duration.CurrentDuration.Ticks.ShouldBe(51);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public void TimestampFailure_PropagatesAndOnlyRunsTheChildIfEntrySucceeded(int failingRead, int expectedChildCalls)
    {
        var timestampFailure = new InvalidOperationException("timestamp failure");
        var clock = new ManualClock { FailOnRead = failingRead, Failure = timestampFailure };
        var probe = new Probe { ChildFailure = new OperationCanceledException("timed cancellation") };
        var source = new ProbeMutation(probe);
        var operation = Typed(ResolutionScope.Create(clock, TestContext.Current.CancellationToken)).Resolve(source.Timed(new Duration()));

        Should.Throw<InvalidOperationException>(() => InvokeOperation(operation)).ShouldBeSameAs(timestampFailure);
        probe.ChildCalls.ShouldBe(expectedChildCalls);
    }

    [Theory]
    [InlineData(false, 22)]
    [InlineData(true, 17)]
    public void Timing_IncludesTheObserverOnlyWhenItIsInsideTheTimedBoundary(bool timingInside, long expectedTicks)
    {
        var clock = new ManualClock();
        var duration = new Duration();
        var source = new ProbeMutation(new Probe { ChildAction = () => clock.Advance(17) });
        var observer = new Probe { AfterSuccess = () => clock.Advance(5) };
        IOperator<Mutation, RealVector> configured = timingInside
            ? new Lifecycle<Mutation>(source.Timed(duration), observer)
            : new Lifecycle<Mutation>(source, observer).Timed(duration);
        var scope = ResolutionScope.Create(clock, TestContext.Current.CancellationToken);

        InvokeOperation(Typed(scope).Resolve(configured));

        scope.Results.Result(duration).CurrentDuration.Ticks.ShouldBe(expectedTicks);
    }

    private sealed class Probe
    {
        public int Entries { get; set; }
        public int ChildCalls { get; set; }
        public int SuccessCalls { get; set; }
        public Exception? EntryFailure { get; set; }
        public Exception? ChildFailure { get; set; }
        public Action? ChildAction { get; set; }
        public Action? AfterSuccess { get; set; }
        public int Wraps { get; set; }
        public List<string> Events { get; } = [];
        public List<int> Work { get; } = [];
    }

    private readonly struct LifecycleWrapper(Probe probe, bool countsWork) : IInvocationWrapper
    {
        public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult>
        {
            var id = ++probe.Entries;
            probe.Events.Add($"enter:{id}");
            if (probe.EntryFailure is { } entryFailure)
                ThrowFailure(entryFailure);
            try
            {
                var result = invocation.Proceed();
                probe.Events.Add($"success:{id}");
                probe.SuccessCalls++;
                probe.Work.Add(countsWork ? invocation.CountCandidateWork(result) : 0);
                probe.AfterSuccess?.Invoke();
                return result;
            }
            catch (Exception)
            {
                probe.Events.Add($"fault:{id}");
                throw;
            }
            finally
            {
                probe.Events.Add($"finally:{id}");
            }
        }
    }

    // Places the lifecycle wrapper around its child's executor, for whichever operation and state view it is resolved.
    private sealed record Lifecycle<TOperation> : WrappingOperator<TOperation, RealVector>
        where TOperation : IOperation<TOperation>
    {
        public Lifecycle(IOperator<TOperation, RealVector> childOperator, Probe probe)
            : base(childOperator)
        {
            Probe = probe;
        }

        public Probe Probe { get; init; }

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<RealVector, TSearchSpace, TProblem, TSearchState> scope)
        {
            Probe.Wraps++;
            var operation = OperationInfo.For<TOperation, RealVector, TSearchState>();
            return operation.Wrap(scope.ResolveOperator(ChildOperator), new LifecycleWrapper(Probe, operation.SupportsCandidateWork));
        }
    }

    private sealed record ProbeMutation(Probe Probe) : StatelessMutator<RealVector>
    {
        public override IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random)
        {
            Probe.ChildCalls++;
            Probe.Events.Add("child");
            Probe.ChildAction?.Invoke();
            if (Probe.ChildFailure is { } failure)
                ThrowFailure(failure);
            return parents;
        }
    }

    private sealed class ManualClock : TimeProvider
    {
        private long now;
        public int Reads { get; private set; }
        public int FailOnRead { get; set; } = -1;
        public Exception Failure { get; set; } = new InvalidOperationException("clock failure");
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public void Advance(long ticks) => now += ticks;
        public override long GetTimestamp()
        {
            Reads++;
            if (Reads == FailOnRead)
                ThrowFailure(Failure);
            return now;
        }
    }
}
