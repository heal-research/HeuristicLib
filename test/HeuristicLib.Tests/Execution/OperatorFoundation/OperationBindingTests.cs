using System.Diagnostics;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.ExecutionInfrastructure.OperatorFoundation;

public sealed class OperationBindingTests
{
    private static readonly TestFunctionProblem Problem = new(new SphereFunction(1));
    private static readonly RealVector[] Candidates = [new(1.0), new(2.0), new(3.0)];

    public enum OperationCase
    {
        Creation,
        Crossover,
        Mutation,
        Evaluation,
        Selection,
        Refinement,
        Replacement,
        Termination,
        Interception,
    }

    public static TheoryData<OperationCase> Operations => new(Enum.GetValues<OperationCase>());

    public static TheoryData<OperationCase, int> OperationsWithDeclaredWork => new()
    {
        { OperationCase.Creation, 2 },
        { OperationCase.Crossover, 2 },
        { OperationCase.Mutation, 2 },
        { OperationCase.Evaluation, 3 },
        { OperationCase.Selection, 2 },
        { OperationCase.Refinement, 2 },
        { OperationCase.Replacement, 2 },
        { OperationCase.Termination, 0 },
        { OperationCase.Interception, 0 },
    };

    public static TheoryData<OperationCase> OperationsWithoutCandidateWork => new()
    {
        OperationCase.Termination,
        OperationCase.Interception,
    };

    public static TheoryData<OperationCase, int> CandidateCountingOperations =>
        new(OperationsWithDeclaredWork.Where(row => row.Data.Item2 > 0).Select(row => row.Data));

    [Theory]
    [MemberData(nameof(Operations))]
    public void Inspection_CountsAndTimesSuccessfulCallsOnTheSameExecutor(OperationCase operation)
    {
        var source = new AllOperations();
        var inspection = new Inspection(new Counter(), new Duration());
        var scope = ResolutionScope.Create(new AdvancingTimeProvider());
        var executor = ResolveOperation(scope, source, operation, inspection: inspection);

        InvokeOperation(executor, operation);
        InvokeOperation(executor, operation);

        scope.Results.Result(inspection.Counter).CurrentCount.ShouldBe(2);
        scope.Results.Result(inspection.Duration).CurrentDuration.ShouldBe(TimeSpan.FromSeconds(2));
        source.Invocations.ShouldBe(2);
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public void Inspection_TimesFailedCallsAndLeavesTheInvocationCountAtZero(OperationCase operation)
    {
        var failure = new InvalidOperationException("operation failure");
        var source = new AllOperations { Failure = failure };
        var inspection = new Inspection(new Counter(), new Duration());
        var scope = ResolutionScope.Create(new AdvancingTimeProvider());
        var executor = ResolveOperation(scope, source, operation, inspection: inspection);

        Should.Throw<InvalidOperationException>(() => InvokeOperation(executor, operation)).ShouldBeSameAs(failure);

        scope.Results.Result(inspection.Counter).CurrentCount.ShouldBe(0);
        scope.Results.Result(inspection.Duration).CurrentDuration.ShouldBe(TimeSpan.FromSeconds(1));
        source.Invocations.ShouldBe(1);
    }

    [Theory]
    [MemberData(nameof(CandidateCountingOperations))]
    public void Inspection_CountsEachOperationsDeclaredCandidateWork(OperationCase operation, int expectedPerCall)
    {
        var source = new AllOperations();
        var inspection = new Inspection(new Counter(), new Duration(), OperatorCountMetric.Candidates);
        var scope = ResolutionScope.Create();
        var executor = ResolveOperation(scope, source, operation, inspection: inspection);

        InvokeOperation(executor, operation);
        InvokeOperation(executor, operation);

        scope.Results.Result(inspection.Counter).CurrentCount.ShouldBe(expectedPerCall * 2);
        source.Invocations.ShouldBe(2);
    }

    [Theory]
    [MemberData(nameof(OperationsWithDeclaredWork))]
    public void EveryOperationPreservesItsDomainCallAndReportsDeclaredWork(OperationCase operation, int expectedWork)
    {
        var source = new AllOperations();
        var probe = new HookProbe();
        var scope = ResolutionScope.Create();
        InvokeOperation(scope, source, operation, new ProbeWrapping(probe));
        probe.Work.ShouldBe(expectedWork);
        probe.Successes.ShouldBe(1);
        probe.Cleanups.ShouldBe(1);
        source.Invocations.ShouldBe(1);
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public void EveryOperationRetriesItsNamedCallWithoutReconstructingTheChild(OperationCase operation)
    {
        foreach (var failures in new[] { 0, 2, 3 })
        {
            var failure = new RetryableOperationException("again");
            var source = new AllOperations { Failure = failure, FailuresBeforeSuccess = failures };
            var error = Record.Exception(() => InvokeOperation(ResolutionScope.Create(), source, operation, retry: true));
            if (failures < 3)
                error.ShouldBeNull();
            else
                error.ShouldBeSameAs(failure);
            source.Invocations.ShouldBe(Math.Min(failures + 1, 3));
            source.Preparations.ShouldBe(1);
            source.Constructions.ShouldBe(1);
            source.RandomSources[0].ShouldNotBeNull();
            source.RandomSources.ShouldAllBe(random => ReferenceEquals(random, source.RandomSources[0]));
        }
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public void EveryOperationSupportsAnInvocationWrapperThatInvokesItsChildTwice(OperationCase operation)
    {
        var source = new AllOperations();
        var twice = new TwiceWrapping();
        var scope = ResolutionScope.Create();

        InvokeOperation(scope, source, operation, twice);

        twice.Wraps.ShouldBe(1);
        source.Preparations.ShouldBe(1);
        source.Constructions.ShouldBe(1);
        source.Invocations.ShouldBe(2);
        source.RandomSources.ShouldAllBe(random => ReferenceEquals(random, source.RandomSources[0]));
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public void EveryOperationExposesTheCallsRandomAndProceedsWithAnotherRandom(OperationCase operation)
    {
        var source = new AllOperations();
        var fork = RandomNumberGenerator.Create(2);
        var recorder = new InvocationRecorder();
        var scope = ResolutionScope.Create();

        InvokeOperation(scope, source, operation, new RedirectingWrapping(null, fork, recorder));

        source.RandomSources.ShouldBe([fork]);
        recorder.Random.ShouldNotBeNull().ShouldNotBeSameAs(fork);
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public void EveryOperationProceedsWithAnotherExecutorOfTheSameOperation(OperationCase operation)
    {
        var source = new AllOperations();
        var other = new AllOperations();
        var recorder = new InvocationRecorder();
        var otherExecutor = ResolveOperation(ResolutionScope.Create(), other, operation);
        var scope = ResolutionScope.Create();

        InvokeOperation(scope, source, operation, new RedirectingWrapping(otherExecutor, null, recorder));

        source.Invocations.ShouldBe(0);
        other.Invocations.ShouldBe(1);
        other.RandomSources.ShouldBe([recorder.Random.ShouldNotBeNull()]);
    }

    [Fact]
    public void InvocationWrappersBindOncePerExecutorAndRetainTheirOwnChildWrappers()
    {
        var source = new AllOperations();
        IOperator<Mutation, RealVector> mutation = source;
        var factory = new TwiceWrapping();
        IOperator<Mutation, RealVector> wrapped = new Wrapped<Mutation>(mutation, factory);
        var root = ResolutionScope.Create();
        var first = root.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(Problem).Resolve(wrapped);
        factory.Wraps.ShouldBe(1);
        source.Invocations.ShouldBe(0);
        var random = RandomNumberGenerator.Create(1);
        for (var i = 0; i < 3; i++)
            first.Mutate(Candidates, random).ShouldBeSameAs(AllOperations.Output);
        factory.Wraps.ShouldBe(1);

        var counted = wrapped.Counting(mutation, out var calls);
        var contextCalls = root.Results.Result(calls);
        var secondScope = root.CreateChildScope();
        var second = secondScope
            .For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(Problem).Resolve(counted);
        factory.Wraps.ShouldBe(2);
        second.Mutate(Candidates, random).ShouldBeSameAs(AllOperations.Output);
        contextCalls.CurrentCount.ShouldBe(2);
        first.Mutate(Candidates, random).ShouldBeSameAs(AllOperations.Output);
        contextCalls.CurrentCount.ShouldBe(2);
        source.Preparations.ShouldBe(2);
        source.Constructions.ShouldBe(2);
        source.Invocations.ShouldBe(10);
        factory.Wraps.ShouldBe(2);
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public void EveryOperationReportsFaultAndCleansUpOnce(OperationCase operation)
    {
        var failure = new OperationCanceledException("operation canceled");
        var source = new AllOperations { Failure = failure };
        var probe = new HookProbe();
        var scope = ResolutionScope.Create();
        Assert.Throws<OperationCanceledException>(() => InvokeOperation(scope, source, operation, new ProbeWrapping(probe))).ShouldBeSameAs(failure);
        probe.Failure.ShouldBeSameAs(failure);
        probe.Successes.ShouldBe(0);
        probe.Cleanups.ShouldBe(1);
        source.Invocations.ShouldBe(1);
    }

    [Theory]
    [MemberData(nameof(OperationsWithoutCandidateWork))]
    public void CandidateMetricRejectionPrecedesPrivateDataConstruction(OperationCase operation)
    {
        var source = new AllOperations();
        var root = ResolutionScope.Create();
        var measured = root.CreateChildScope();
        var failure = Assert.Throws<InvalidOperationException>(() => InvokeOperation(measured, source, operation, new CandidateMetric()));
        failure.Message.ShouldContain(operation.ToString());
        failure.Message.ShouldContain("candidate budget");
        failure.Message.ShouldContain(nameof(AllOperations));
        source.Constructions.ShouldBe(0);
        // Rejection precedes the hook and all private data construction.
        source.Preparations.ShouldBe(0);
        InvokeOperation(root, source, operation);
        source.Constructions.ShouldBe(1);
        source.Preparations.ShouldBe(1);
    }

    [Theory]
    [MemberData(nameof(OperationsWithoutCandidateWork))]
    public void OperationsWithoutCandidateWorkReportNoneAndThrowWhenAskedForIt(OperationCase operation)
    {
        var source = new AllOperations();
        var probe = new HookProbe();
        var scope = ResolutionScope.Create();

        Assert.Throws<NotSupportedException>(() => InvokeOperation(scope, source, operation, new CandidateWorkWrapping(probe)));
        probe.Successes.ShouldBe(0);
        source.Invocations.ShouldBe(1);
    }

    [Fact]
    public void UnsupportedExternalScalarMetricRejectsBeforeItsChildIsResolved()
    {
        var child = new SharedOperations(new ProbeLog());
        var source = new Forward<Checksum, RealVector>(child);
        var scope = ResolutionScope.Create();
        var failure = Assert.Throws<InvalidOperationException>(() =>
            scope.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(Problem).Resolve(new Wrapped<Checksum>(source, new CandidateMetric())));
        failure.Message.ShouldContain(nameof(Checksum));
        child.Log.Preparations.ShouldBe(0);
    }

    // The one hook's executor must serve each operation requested, and resolution says so whichever comes first.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOperationTheHooksExecutorDoesNotServe_IsRejected(bool unservedFirst)
    {
        var source = new MutatorAddingEvaluation();
        var typed = ResolutionScope.Create().For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(Problem);
        Action served = () => typed.Resolve((IOperator<Mutation, RealVector>)source);
        Action unserved = () => typed.Resolve((IOperator<Evaluation, RealVector>)source);

        if (!unservedFirst)
            served();
        Should.Throw<InvalidOperationException>(unserved).Message.ShouldContain(nameof(MutatorAddingEvaluation));
    }

    // Different problems allow one configuration to serve distinct candidate types in the same scope.
    [Fact]
    public void DifferentCandidatesOnDifferentProblems_ConstructTheirOwnExecutors()
    {
        var source = new TwoCandidateMutator();
        var scope = ResolutionScope.Create();
        scope.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(Problem).Resolve((IOperator<Mutation, RealVector>)source);

        var integerProblem = FuncProblem.Create(static (int x) => x, HEAL.HeuristicLib.Tests.TestSupport.Mocks.DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        scope.For<int, ISearchSpace<int>, IProblem<int, ISearchSpace<int>>>(integerProblem).Resolve((IOperator<Mutation, int>)source).ShouldNotBeNull();
    }

    private static IExecutor ResolveOperation(ResolutionScope scope, AllOperations source, OperationCase operation, Wrapping? wrapping = null, bool retry = false, Inspection? inspection = null)
    {
        var typed = scope.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, ProbeState>(Problem);
        IOperator<TOperation, RealVector> Wrap<TOperation>(IOperator<TOperation, RealVector> child)
            where TOperation : IOperation<TOperation>
        {
            IOperator<TOperation, RealVector> wrapped = wrapping is null ? child : new Wrapped<TOperation>(child, wrapping);
            if (retry)
                wrapped = wrapped.Retry(3);
            if (inspection is { } measure)
                wrapped = (measure.Metric == OperatorCountMetric.Invocations
                    ? wrapped.Counted(measure.Counter)
                    : wrapped.Counted(measure.Counter, measure.Metric)).Timed(measure.Duration);
            return wrapped;
        }

        return operation switch
        {
            OperationCase.Creation => typed.ResolveOperator(Wrap((IOperator<Creation, RealVector>)source)),
            OperationCase.Crossover => typed.ResolveOperator(Wrap((IOperator<Crossover, RealVector>)source)),
            OperationCase.Mutation => typed.ResolveOperator(Wrap((IOperator<Mutation, RealVector>)source)),
            OperationCase.Evaluation => typed.ResolveOperator(Wrap((IOperator<Evaluation, RealVector>)source)),
            OperationCase.Selection => typed.ResolveOperator(Wrap((IOperator<Selection, RealVector>)source)),
            OperationCase.Refinement => typed.ResolveOperator(Wrap((IOperator<Refinement, RealVector>)source)),
            OperationCase.Replacement => typed.ResolveOperator(Wrap((IOperator<Replacement, RealVector>)source)),
            OperationCase.Termination => typed.ResolveOperator(Wrap((IOperator<Termination, RealVector>)source)),
            OperationCase.Interception => typed.ResolveOperator(Wrap((IOperator<Interception<ProbeState>, RealVector>)source)),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
    }

    private static void InvokeOperation(ResolutionScope scope, AllOperations source, OperationCase operation, Wrapping? wrapping = null, bool retry = false) =>
        InvokeOperation(ResolveOperation(scope, source, operation, wrapping, retry), operation);

    private static void InvokeOperation(IExecutor executor, OperationCase operation)
    {
        var random = RandomNumberGenerator.Create(1);
        var population = Candidates.ToEvaluated<RealVector>([1.0, 2.0, 3.0]);
        switch (operation)
        {
            case OperationCase.Creation:
                ((ICreationExecutor<RealVector>)executor).Create(3, random).ShouldBeSameAs(AllOperations.Output);
                break;
            case OperationCase.Crossover:
                ((ICrossoverExecutor<RealVector>)executor).Cross([new(Candidates[0], Candidates[1])], random).ShouldBeSameAs(AllOperations.Output);
                break;
            case OperationCase.Mutation:
                ((IMutationExecutor<RealVector>)executor).Mutate(Candidates, random).ShouldBeSameAs(AllOperations.Output);
                break;
            case OperationCase.Evaluation:
                ((IEvaluationExecutor<RealVector>)executor).Evaluate(Candidates, random).ShouldBeEmpty();
                break;
            case OperationCase.Selection:
                ((ISelectionExecutor<RealVector>)executor).Select(population, 3, random).ShouldBeSameAs(AllOperations.Population);
                break;
            case OperationCase.Refinement:
                ((IRefinementExecutor<RealVector>)executor).Refine(Candidates, random).ShouldBeSameAs(AllOperations.Output);
                break;
            case OperationCase.Replacement:
                ((IReplacementExecutor<RealVector>)executor).Replace(population, population, 3, random).ShouldBeSameAs(AllOperations.Population);
                break;
            case OperationCase.Termination:
                ((ITerminationExecutor<ProbeState>)executor).IsTerminalState(new ProbeState(), random).ShouldBeTrue();
                break;
            case OperationCase.Interception:
                var state = new ProbeState();
                ((IInterceptionExecutor<ProbeState>)executor).Transform(state, null, random).ShouldBeSameAs(state);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }

    private sealed record Inspection(Counter Counter, Duration Duration, OperatorCountMetric Metric = OperatorCountMetric.Invocations);

    private sealed class AdvancingTimeProvider : TimeProvider
    {
        private long timestamp;
        public override long TimestampFrequency => 1;
        public override long GetTimestamp() => timestamp++;
    }

    private sealed class HookProbe
    {
        public int Work { get; set; }
        public int Successes { get; set; }
        public int Cleanups { get; set; }
        public Exception? Failure { get; set; }
    }

    private readonly struct ProbeWrapper(HookProbe probe, bool countsWork) : IInvocationWrapper
    {
        public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult>
        {
            try
            {
                var result = invocation.Proceed();
                probe.Work = countsWork ? invocation.CountCandidateWork(result) : 0;
                probe.Successes++;
                return result;
            }
            catch (Exception failure)
            {
                probe.Failure = failure;
                throw;
            }
            finally
            {
                probe.Cleanups++;
            }
        }
    }

    // Wraps its child's executor for whichever operation it is resolved, as an external author writes one wrapper for every
    // operation. What the wrapper does comes from the test.
    private sealed record Wrapped<TOperation> : WrappingOperator<TOperation, RealVector>
        where TOperation : IOperation<TOperation>
    {
        public Wrapped(IOperator<TOperation, RealVector> childOperator, Wrapping wrapping)
            : base(childOperator)
        {
            wrapping.Check(childOperator);
            Wrapping = wrapping;
        }

        public Wrapping Wrapping { get; init; }

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<RealVector, TSearchSpace, TProblem, TSearchState> scope) =>
            Wrapping.Wrap(scope.ResolveOperator(ChildOperator), OperationInfo.For<TOperation, RealVector, TSearchState>());
    }

    // What a wrapper does around the executor of any operation, and what it rejects when it is placed.
    private abstract class Wrapping
    {
        public virtual void Check<TOperation>(IOperator<TOperation, RealVector> child) where TOperation : IOperation<TOperation> { }

        public abstract IExecutor Wrap(IExecutor executor, OperationInfo operation);
    }

    private sealed class ProbeWrapping(HookProbe probe) : Wrapping
    {
        public override IExecutor Wrap(IExecutor executor, OperationInfo operation) =>
            operation.Wrap(executor, new ProbeWrapper(probe, operation.SupportsCandidateWork));
    }

    // Asks for candidate work without checking the operation, which only a faulty wrapper does.
    private sealed class CandidateWorkWrapping(HookProbe probe) : Wrapping
    {
        public override IExecutor Wrap(IExecutor executor, OperationInfo operation)
        {
            operation.SupportsCandidateWork.ShouldBeFalse();
            return operation.Wrap(executor, new ProbeWrapper(probe, countsWork: true));
        }
    }

    private readonly struct Twice : IInvocationWrapper
    {
        public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult>
        {
            _ = invocation.Proceed();
            return invocation.Proceed();
        }
    }

    private sealed class TwiceWrapping : Wrapping
    {
        public int Wraps { get; private set; }

        public override IExecutor Wrap(IExecutor executor, OperationInfo operation)
        {
            Wraps++;
            return operation.Wrap(executor, new Twice());
        }
    }

    private sealed class InvocationRecorder
    {
        public IRandomNumberGenerator? Random { get; set; }
    }

    private readonly struct RedirectingWrapper(IExecutor? executor, IRandomNumberGenerator? random, InvocationRecorder recorder) : IInvocationWrapper
    {
        public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult>
        {
            recorder.Random = invocation.Random;
            return invocation.Proceed(executor, random);
        }
    }

    private sealed class RedirectingWrapping(IExecutor? target, IRandomNumberGenerator? random, InvocationRecorder recorder) : Wrapping
    {
        public override IExecutor Wrap(IExecutor executor, OperationInfo operation) =>
            operation.Wrap(executor, new RedirectingWrapper(target, random, recorder));
    }


    // Rejects an operation without candidate work when it is placed, before anything is resolved.
    private sealed class CandidateMetric : Wrapping
    {
        public override void Check<TOperation>(IOperator<TOperation, RealVector> child)
        {
            if (!TOperation.SupportsCandidateWork)
                throw new InvalidOperationException($"{typeof(TOperation).Name} declares no candidate work, so a candidate budget cannot measure {child.GetType().Name}.");
        }

        public override IExecutor Wrap(IExecutor executor, OperationInfo operation) => executor;
    }

    // Inherits its mutator's hook, whose executor performs no evaluation.
    private sealed record MutatorAddingEvaluation : StatelessMutator<RealVector>, IOperator<Evaluation, RealVector>
    {
        public override IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random) => parents;
    }

    // Implements the hook once per candidate, and each executor serves its own candidate only.
    private sealed class TwoCandidateMutator : IOperator<Mutation, RealVector>, IOperator<Mutation, int>
    {
        IExecutor IOperator<RealVector>.CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<RealVector, TSearchSpace, TProblem, TSearchState> scope) => new Executor<RealVector>();

        IExecutor IOperator<int>.CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope) => new Executor<int>();

        private sealed class Executor<TCandidate> : MutationExecutor<TCandidate>
        {
            public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) => parents;
        }
    }

    private sealed class AllOperations : IOperator<Creation, RealVector>, IOperator<Crossover, RealVector>,
        IOperator<Mutation, RealVector>, IOperator<Evaluation, RealVector>, IOperator<Selection, RealVector>,
        IOperator<Refinement, RealVector>, IOperator<Replacement, RealVector>, IOperator<Termination, RealVector>,
        IOperator<Interception<ProbeState>, RealVector>
    {
        public static readonly RealVector[] Output = [new(4.0), new(5.0)];
        public static readonly IReadOnlyList<EvaluatedCandidate<RealVector>> Population = Output.ToEvaluated<RealVector>([4.0, 5.0]);
        public int Preparations { get; private set; }
        public int Constructions { get; private set; }
        public int Invocations { get; private set; }
        public Exception? Failure { get; init; }
        public int FailuresBeforeSuccess { get; init; } = int.MaxValue;
        public List<IRandomNumberGenerator> RandomSources { get; } = [];

        // One public method implements every operation's CreateExecutor, whose signature does not name the operation.
        // Each executor prepares private data during construction.
        public IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<RealVector, TSearchSpace, TProblem, TSearchState> scope)
            where TSearchSpace : class, ISearchSpace<RealVector>
            where TProblem : class, IProblem<RealVector, TSearchSpace>
            where TSearchState : class, ISearchState
        {
            Preparations++;
            Constructions++;
            return new Executor(this);
        }

        private void Call(IRandomNumberGenerator random)
        {
            RandomSources.Add(random);
            Invocations++;
            if (Failure is { } failure && Invocations <= FailuresBeforeSuccess)
                throw failure;
        }

        private sealed class Executor(AllOperations source) :
            ICreationExecutor<RealVector>,
            ICrossoverExecutor<RealVector>,
            IMutationExecutor<RealVector>,
            IEvaluationExecutor<RealVector>,
            ISelectionExecutor<RealVector>,
            IRefinementExecutor<RealVector>,
            IReplacementExecutor<RealVector>,
            ITerminationExecutor<ISearchState>,
            IInterceptionExecutor<ProbeState>
        {
            public IReadOnlyList<RealVector> Create(int count, IRandomNumberGenerator random) { source.Call(random); return Output; }
            public IReadOnlyList<RealVector> Cross(IReadOnlyList<Parents<RealVector>> parents, IRandomNumberGenerator random) { source.Call(random); return Output; }
            public IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random) { source.Call(random); return Output; }
            // Empty objective output deliberately distinguishes input work from result cardinality.
            public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random) { source.Call(random); return []; }
            public IReadOnlyList<EvaluatedCandidate<RealVector>> Select(IReadOnlyList<EvaluatedCandidate<RealVector>> population, int count, IRandomNumberGenerator random) { source.Call(random); return Population; }
            public IReadOnlyList<RealVector> Refine(IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random) { source.Call(random); return Output; }
            public IReadOnlyList<EvaluatedCandidate<RealVector>> Replace(IReadOnlyList<EvaluatedCandidate<RealVector>> previousPopulation, IReadOnlyList<EvaluatedCandidate<RealVector>> offspringPopulation, int count, IRandomNumberGenerator random) { source.Call(random); return Population; }
            public bool IsTerminalState(ISearchState state, IRandomNumberGenerator random) { source.Call(random); return true; }
            public ProbeState Transform(ProbeState currentState, ProbeState? previousState, IRandomNumberGenerator random) { source.Call(random); return currentState; }
        }
    }
}
