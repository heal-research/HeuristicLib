using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using SinglePointCrossover = HEAL.HeuristicLib.RealVectors.SinglePointCrossover;
using UniformDistributedCreator = HEAL.HeuristicLib.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.Composition.Algorithms;

public class CycleAlgorithmTests
{
    /// <summary>
    /// A nonpositive cycle limit is a stable value rather than a rejected one: it runs no cycles.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CycleAlgorithm_WithNonpositiveMaximumCycles_RunsNoCycles(int maximumCycles)
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var cycle = CycleAlgorithm.Create(new AdditiveStepAlgorithm(1)) with
        {
            MaximumCycles = maximumCycles
        };

        cycle.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ShouldBeEmpty();
    }

    [Fact]
    public void CycleAlgorithm_WithoutAlgorithms_IsRejected()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var cycle = CycleAlgorithm.Create(new AdditiveStepAlgorithm(1)) with
        {
            Algorithms = []
        };

        Should.Throw<InvalidOperationException>(() =>
                cycle.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList())
            .Message.ShouldContain("Algorithms: must not be empty");
    }

    [Fact]
    public void CycleAlgorithm_RetriesCyclesWithoutProgressUntilMaximumCycles()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var algorithm = new NoProgressAlgorithm();
        var cycle = CycleAlgorithm.Create(algorithm) with
        {
            MaximumCycles = 3
        };

        var states = cycle.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.ShouldBeEmpty();
        algorithm.ExecutionCount.ShouldBe(3);
    }

    // A blocked user interface thread runs no posted work, so an await that posts to it would wait forever.
    [Fact]
    public void CycleAlgorithm_WithoutProgress_CompletesOnABlockedSynchronizationContext()
    {
        var cycle = new NoProgressAlgorithm().CycleWith(new NoProgressAlgorithm(), maximumCycles: 3);
        var run = cycle.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new BlockedSynchronizationContext());
            failure = Record.Exception(() => { _ = run.Complete(); });
        })
        { IsBackground = true };

        thread.Start();

        thread.Join(TimeSpan.FromSeconds(10)).ShouldBeTrue("Complete did not return.");
        failure.ShouldBeOfType<InvalidOperationException>();
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public void CycleAlgorithm_EndlessWithoutProgress_RunsUntilCanceled()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var algorithm = new NoProgressAlgorithm { Executing = count => { if (count == 5) cancellation.Cancel(); } };
        var run = CycleAlgorithm.Create(algorithm).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        Should.Throw<OperationCanceledException>(() => { _ = run.Complete(); });

        algorithm.ExecutionCount.ShouldBe(5);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public void CycleAlgorithm_ContinuesWhenALaterChildProducesProgress()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var firstAlgorithm = new NoProgressAlgorithm();
        var cycle = firstAlgorithm.CycleWith(new AdditiveStepAlgorithm(1), maximumCycles: 2);

        var states = cycle.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.Select(MetaAlgorithmTestHelpers.StateCandidate).ShouldBe([1, 2]);
    }

    [Fact]
    public void CycleAlgorithm_ChecksCancellationBeforeCreatingAChildExecution()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var evaluator = new CountingResolutionEvaluator();
        var algorithm = new CountingExecutionAlgorithm(1, evaluator);
        var cycle = CycleAlgorithm.Create(algorithm);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Should.Throw<OperationCanceledException>(() => cycle.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: cts.Token).ToList());

        algorithm.ExecutionCount.ShouldBe(0);
    }

    [Fact]
    public void CycleAlgorithm_RunStreaming_RepeatsStagesAndPassesStateAcrossCycles()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var cycle = new AdditiveStepAlgorithm(1).CycleWith(new AdditiveStepAlgorithm(10), maximumCycles: 2);

        var states = cycle.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.Select(MetaAlgorithmTestHelpers.StateCandidate).ShouldBe([1, 11, 12, 22]);
        states.Select(MetaAlgorithmTestHelpers.StateObjective).ShouldBe([1.0, 11.0, 12.0, 22.0]);
    }

    // A cycle without a limit never hands over, so an algorithm after it could not run.
    [Fact]
    public void CycleWith_OnACycleWithoutALimit_AddsToItsList()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var cycle = new AdditiveStepAlgorithm(1).CycleWith(new AdditiveStepAlgorithm(10)).CycleWith(new AdditiveStepAlgorithm(100), maximumCycles: 2);

        var states = cycle.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();

        cycle.Algorithms.Count.ShouldBe(3);
        states.Select(MetaAlgorithmTestHelpers.StateCandidate).ShouldBe([1, 11, 111, 112, 122, 222]);
    }

    [Fact]
    public void CycleWith_OnACycleWithALimit_KeepsItAsOneTurn()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var cycle = new AdditiveStepAlgorithm(1).CycleWith(new AdditiveStepAlgorithm(10), maximumCycles: 2).CycleWith(new AdditiveStepAlgorithm(100), maximumCycles: 1);

        var states = cycle.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.Select(MetaAlgorithmTestHelpers.StateCandidate).ShouldBe([1, 11, 12, 22, 122]);
    }

    [Fact]
    public void CycleAlgorithm_WithInnerGeneticAlgorithmBudgetAndExternalEarlyStopping_YieldsPartialThirdCycle()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var ga = CreateStampedGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 3
        };
        var cycle = CycleAlgorithm.Create(ga) with
        {
            MaximumCycles = 5
        };

        var states = cycle.TerminatedAfterIterations(8)
            .RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken)
            .ToList();

        states.Count.ShouldBe(8);
        states.Select(GetStateStamp).ShouldBe([1.0, 2.0, 3.0, 1.0, 2.0, 3.0, 1.0, 2.0]);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void CycleAlgorithm_SharingItsAlgorithm_KeepsOneExecutorWithPrivateChildren(bool newExecutionInstancesPerCycle, int expectedAlgorithmExecutions)
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var evaluator = new CountingResolutionEvaluator();
        var algorithm = new CountingExecutionAlgorithm(1, evaluator);
        var fresh = CycleAlgorithm.Create(algorithm) with { MaximumCycles = 2 };
        IAlgorithm<int, PopulationState<int>> cycle = newExecutionInstancesPerCycle ? fresh : fresh.Sharing(algorithm);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        _ = scope.Resolve<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>>(evaluator, problem);
        var cycleExecutor = scope.Resolve<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>>(cycle, problem);

        var states = cycleExecutor.RunStreamingAsync(RandomNumberGenerator.Create(42), ct: TestContext.Current.CancellationToken).ToBlockingEnumerable(TestContext.Current.CancellationToken).ToList();

        states.Select(MetaAlgorithmTestHelpers.StateCandidate).ShouldBe([1, 2]);
        algorithm.ExecutionCount.ShouldBe(expectedAlgorithmExecutions);
        evaluator.ExecutionCount.ShouldBe(1 + expectedAlgorithmExecutions);
    }

    /// <summary>
    /// A request for a narrower problem type uses the scope's Cycle executor, which serves it, with its shared executors.
    /// </summary>
    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 1)]

    public void CycleAlgorithm_RequestedForANarrowerProblem_UsesTheExecutorOfItsScope(bool shared, int expectedAlgorithmExecutions)
    {
        var problem = (FuncProblem<int, DummySearchSpace<int>>)MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var algorithm = new CountingExecutionAlgorithm(1, new CountingResolutionEvaluator());
        var fresh = CycleAlgorithm.Create(algorithm) with { MaximumCycles = 2 };
        IAlgorithm<int, PopulationState<int>> cycle = shared ? fresh.Sharing(algorithm) : fresh;
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var general = scope.Resolve<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>>(cycle, problem);
        var concrete = scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, PopulationState<int>>(cycle, problem);
        concrete.ShouldBeSameAs(general);

        general.RunStreamingAsync(RandomNumberGenerator.Create(42), ct: TestContext.Current.CancellationToken).ToBlockingEnumerable(TestContext.Current.CancellationToken).Count().ShouldBe(2);
        concrete.RunStreamingAsync(RandomNumberGenerator.Create(42), ct: TestContext.Current.CancellationToken).ToBlockingEnumerable(TestContext.Current.CancellationToken).Count().ShouldBe(2);

        algorithm.ExecutionCount.ShouldBe(expectedAlgorithmExecutions);
    }

    private static GeneticAlgorithm<RealVector> CreateStampedGeneticAlgorithm(
      TestFunctionProblem problem)
    {
        return new GeneticAlgorithm<RealVector>
        {
            PopulationSize = 4,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(0.1, 0.1),
            MutationRate = 0.5,
            Selector = RandomSelector.For(problem),
            Elites = 0,
            Interceptor = new YieldedStateStampingInterceptor()
        };
    }

    private static double GetStateStamp(PopulationState<RealVector> state) =>
      state.Population.EvaluatedCandidates[0].ObjectiveVector[0];

    private sealed record NoProgressAlgorithm
        : Algorithm<NoProgressAlgorithm, int, PopulationState<int>>
    {
        public int ExecutionCount { get; private set; }
        public Action<int>? Executing { get; init; }

        // Counts the executors it builds, one per activation.
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope)
        {
            ExecutionCount++;
            Executing?.Invoke(ExecutionCount);
            return new Executor();
        }

        private sealed class Executor : AlgorithmExecutor<PopulationState<int>>
        {
            public override async IAsyncEnumerable<PopulationState<int>> RunStreamingAsync(IRandomNumberGenerator random, PopulationState<int>? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
            {
                await Task.CompletedTask;
                yield break;
            }
        }
    }

    // Drops posted work, like a thread that is blocked and never pumps its queue.
    private sealed class BlockedSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
        }
    }

    private sealed record YieldedStateStampingInterceptor
        : Interceptor<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>
    {

        protected override IInterceptionExecutor<PopulationState<RealVector>> CreateExecutor(ResolutionScope<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>> scope) =>
        new Executor();

        private sealed class Executor
            : InterceptionExecutor<PopulationState<RealVector>>
        {
            private int yieldedStateCount;

            public override PopulationState<RealVector> Transform(PopulationState<RealVector> currentState, PopulationState<RealVector>? previousState, IRandomNumberGenerator random)
            {
                yieldedStateCount++;
                var objectiveVector = new ObjectiveVector(yieldedStateCount);
                var stampedCandidates = currentState.Population.EvaluatedCandidates
                                .Select(solution => EvaluatedCandidate.From(solution.Candidate, objectiveVector));

                return currentState with
                {
                    Population = Population.From(stampedCandidates)
                };
            }
        }
    }
}
