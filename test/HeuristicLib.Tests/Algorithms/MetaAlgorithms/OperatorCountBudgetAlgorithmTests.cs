using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Terminators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport;
using SinglePointCrossover = HEAL.HeuristicLib.Encodings.RealVectors.SinglePointCrossover;
using UniformDistributedCreator = HEAL.HeuristicLib.Encodings.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.Algorithms.MetaAlgorithms;

public class OperatorCountBudgetAlgorithmTests
{
    [Fact]
    public void TimeBasedConfigurations_DeclareOnlyTheirDataAndCompareEqual()
    {
        var problem = CreateProblem();
        var firstTerminator = AfterElapsedTimeTerminator.For(problem, TimeSpan.FromSeconds(3));
        var secondTerminator = AfterElapsedTimeTerminator.For(problem, TimeSpan.FromSeconds(3));
        AfterElapsedTimeTerminator<RealVector>.Parameters.Select(parameter => parameter.Name)
            .ShouldBe([nameof(firstTerminator.MaximumElapsedTime)]);
        firstTerminator.ShouldBe(secondTerminator);
        firstTerminator.ShouldNotBeSameAs(secondTerminator);

        var algorithm = CreateAlgorithm(problem);
        var firstBudget = algorithm.LimitedToDuration(TimeSpan.FromSeconds(3));
        var secondBudget = algorithm.LimitedToDuration(TimeSpan.FromSeconds(3));
        AlgorithmDurationBudgetAlgorithm<RealVector, PopulationState<RealVector>>.Parameters.Select(parameter => parameter.Name)
            .ShouldBe([nameof(firstBudget.Algorithm), nameof(firstBudget.MaximumDuration)]);
        firstBudget.ShouldBe(secondBudget);
        firstBudget.ShouldNotBeSameAs(secondBudget);
    }

    [Fact]
    public void CombinedInvocationBudgetCountsMutationAndCrossoverOncePerCallAcrossIndependentRuns()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 6, MutationRate = 1.0 };
        var budget = algorithm.LimitedToCount(3, (g, calls) => g.Substitute(g.Mutator.Invocations.Counting(calls), g.Crossover.Invocations.Counting(calls)));
        var calls = budget.Counter;
        var constructed = new OperatorCountBudgetAlgorithm<RealVector, PopulationState<RealVector>>(
            algorithm with { Mutator = algorithm.Mutator.Counted(calls), Crossover = algorithm.Crossover.Counted(calls) }, calls, 3);
        constructed.ShouldBe(budget);

        for (var trial = 0; trial < 2; trial++)
            budget.RunStreaming(problem, RandomNumberGenerator.Create(42), ct: TestContext.Current.CancellationToken).Count().ShouldBe(3);
        constructed.RunStreaming(problem, RandomNumberGenerator.Create(42), ct: TestContext.Current.CancellationToken).Count().ShouldBe(3);
    }

    [Fact]
    public void CombinedCandidateBudgetSumsWorkFromDifferentOperations()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 6, MutationRate = 1.0 };
        var budget = algorithm.LimitedToCount(6, (g, candidates) => g.Substitute(
            g.Mutator.Invocations.CountingCandidates(candidates),
            g.Crossover.Invocations.CountingCandidates(candidates)));
        var counter = budget.Counter;
        var constructed = new OperatorCountBudgetAlgorithm<RealVector, PopulationState<RealVector>>(
            algorithm with
            {
                Mutator = algorithm.Mutator.Counted(counter, OperatorCountMetric.Candidates),
                Crossover = algorithm.Crossover.Counted(counter, OperatorCountMetric.Candidates)
            }, counter, 6);
        constructed.ShouldBe(budget);
        constructed.RunStreaming(problem, RandomNumberGenerator.Create(42), ct: TestContext.Current.CancellationToken).Count().ShouldBe(2);
    }

    [Fact]
    public void CombinedDurationBudgetSumsMutationAndCrossoverWithConstructorParity()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 6, MutationRate = 1.0 };
        var clock = new AdvancingTimeProvider(TimeSpan.FromSeconds(2));
        var budget = algorithm.LimitedToDuration(TimeSpan.FromSeconds(3), (g, time) => g.Substitute(g.Mutator.Invocations.Timing(time), g.Crossover.Invocations.Timing(time)));
        var time = budget.Duration;
        var constructed = new OperatorDurationBudgetAlgorithm<RealVector, PopulationState<RealVector>>(
            algorithm with { Mutator = algorithm.Mutator.Timed(time), Crossover = algorithm.Crossover.Timed(time) }, time, TimeSpan.FromSeconds(3));
        constructed.ShouldBe(budget);
        budget.RunStreamingWithTime(problem, RandomNumberGenerator.Create(42), clock, ct: TestContext.Current.CancellationToken).Count().ShouldBe(2);
        constructed.RunStreamingWithTime(problem, RandomNumberGenerator.Create(42), clock, ct: TestContext.Current.CancellationToken).Count().ShouldBe(2);
    }

    [Fact]
    public void GeneralDurationBudgetAndSingleSelection_StopAtTheirOwnMeasuredWork()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 5, MutationRate = 1.0 };
        var maximumDuration = TimeSpan.FromSeconds(6);
        var combined = algorithm.LimitedToDuration(maximumDuration,
            (g, time) => g.Substitute(g.Evaluator.Invocations.Timing(time), g.Mutator.Invocations.Timing(time)));
        var single = algorithm.LimitedToDuration(algorithm.Evaluator, maximumDuration);
        var constructed = new OperatorDurationBudgetAlgorithm<RealVector, PopulationState<RealVector>>(
            algorithm.Timing(algorithm.Evaluator, out var duration), duration, maximumDuration);
        var clock = new AdvancingTimeProvider(TimeSpan.FromSeconds(2));

        combined.RunStreamingWithTime(problem, RandomNumberGenerator.Create(42), clock, ct: TestContext.Current.CancellationToken).Count().ShouldBe(2);
        single.RunStreamingWithTime(problem, RandomNumberGenerator.Create(42), clock, ct: TestContext.Current.CancellationToken).Count().ShouldBe(3);
        constructed.RunStreamingWithTime(problem, RandomNumberGenerator.Create(42), clock, ct: TestContext.Current.CancellationToken).Count().ShouldBe(3);
    }

    [Fact]
    public void DurationAccountingAndTheTerminator_UseOneExactlyMeasuredResultPerRun()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 5 };
        var duration = new Duration();
        var configured = algorithm.TerminatedBy(AfterOperatorDurationTerminator.For(problem, duration, TimeSpan.FromTicks(2)))
            .Substitute(algorithm.Evaluator.Invocations.Timing(duration));
        var clock = new AdvancingTimeProvider(TimeSpan.FromTicks(1));
        var first = new AlgorithmRun<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>(
            configured, problem, RandomNumberGenerator.Create(42), clock);
        var second = new AlgorithmRun<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>(
            configured, problem, RandomNumberGenerator.Create(42), clock);

        first.Stream(cancellationToken: TestContext.Current.CancellationToken).Count().ShouldBe(2);
        second.Stream(cancellationToken: TestContext.Current.CancellationToken).Count().ShouldBe(2);
        first.Result(duration).CurrentDuration.ShouldBe(TimeSpan.FromTicks(2));
        second.Result(duration).CurrentDuration.ShouldBe(TimeSpan.FromTicks(2));
        first.Result(duration).ShouldNotBeSameAs(second.Result(duration));
    }

    // One evaluator call handles five candidates. The rows reach each limit in the first or the second state.
    [Theory]
    [InlineData(OperatorCountMetric.Invocations, 1, 1)]
    [InlineData(OperatorCountMetric.Invocations, 2, 2)]
    [InlineData(OperatorCountMetric.Candidates, 2, 1)]
    [InlineData(OperatorCountMetric.Candidates, 6, 2)]
    public void EvaluatorBudget_YieldsThroughTheStateReachingTheLimit(OperatorCountMetric metric, int limit, int expectedStates)
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 5 };
        var limited = metric == OperatorCountMetric.Invocations
            ? algorithm.LimitedToInvocations(algorithm.Evaluator, limit)
            : algorithm.LimitedToCandidates(algorithm.Evaluator, limit);

        var results = limited.RunStreaming(problem, RandomNumberGenerator.Create(42), ct: TestContext.Current.CancellationToken).ToList();

        results.Count.ShouldBe(expectedStates);
        results[0].Population.EvaluatedCandidates.Count.ShouldBe(5);
    }


    // Each state contributes one two-second measurement. At equality the first state is the last.
    // One tick above that measurement allows the second state, which crosses the limit.
    [Theory]
    [InlineData(BudgetKind.OperatorDuration, 0, 1)]
    [InlineData(BudgetKind.OperatorDuration, 1, 2)]
    [InlineData(BudgetKind.AlgorithmDuration, 0, 1)]
    [InlineData(BudgetKind.AlgorithmDuration, 1, 2)]
    public void DurationBudget_YieldsThroughTheStateReachingTheLimit(BudgetKind budget, int extraTicks, int expectedStates)
    {
        var problem = CreateProblem();
        var internalTerminator = new RecordingPopulationTerminator(5);
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 5, Terminator = internalTerminator };
        var step = TimeSpan.FromSeconds(2);
        var limit = step + TimeSpan.FromTicks(extraTicks);
        IAlgorithm<RealVector, PopulationState<RealVector>> limited = budget == BudgetKind.OperatorDuration
            ? algorithm.LimitedToDuration(algorithm.Evaluator, limit)
            : algorithm.LimitedToDuration(limit);

        var results = limited.RunStreamingWithTime(
            problem, RandomNumberGenerator.Create(42), new AdvancingTimeProvider(step), ct: TestContext.Current.CancellationToken).ToList();

        results.Count.ShouldBe(expectedStates);
        results[^1].Population.EvaluatedCandidates.Count.ShouldBe(5);
        internalTerminator.CheckedStateCount.ShouldBe(expectedStates);
        internalTerminator.HasTerminated.ShouldBeFalse();
    }

    [Fact]
    public void WithMaxAlgorithmDuration_CompletesNormally_WhenInnerAlgorithmCompletesFirst()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with
        {
            MaximumGenerations = 2
        };

        var results = algorithm.LimitedToDuration(
            TimeSpan.FromSeconds(10))
            .RunStreamingWithTime(
                problem,
                RandomNumberGenerator.Create(42),
                new AdvancingTimeProvider(TimeSpan.FromSeconds(2)),
                ct: TestContext.Current.CancellationToken)
            .ToList();

        results.Count.ShouldBe(2);
    }

    // The creator is called in the initial state, while crossover and mutation first run in the next state.
    // Each batch contains five candidates, so a candidate limit of six takes a second batch to reach.
    [Theory]
    [InlineData(BudgetKind.OperatorInvocations, 1)]
    [InlineData(BudgetKind.OperatorCandidates, 2)]
    [InlineData(BudgetKind.OperatorDuration, 1)]
    public void CreatorBudget_StopsAtTheInitialState(BudgetKind budget, int limit)
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 5 };

        AssertOperatorBudget(problem, algorithm, algorithm.Creator, budget, limit, expectedStates: 1);
    }

    [Theory]
    [InlineData(BudgetKind.OperatorInvocations, 1, 2)]
    [InlineData(BudgetKind.OperatorCandidates, 6, 3)]
    [InlineData(BudgetKind.OperatorDuration, 1, 2)]
    public void CrossoverBudget_StopsAtTheStateReachingTheLimit(BudgetKind budget, int limit, int expectedStates)
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 5, MutationRate = 0.0 };

        AssertOperatorBudget(problem, algorithm, algorithm.Crossover, budget, limit, expectedStates);
    }

    [Theory]
    [InlineData(BudgetKind.OperatorInvocations, 1, 2)]
    [InlineData(BudgetKind.OperatorCandidates, 6, 3)]
    [InlineData(BudgetKind.OperatorDuration, 1, 2)]
    public void MutatorBudget_StopsAtTheStateReachingTheLimit(BudgetKind budget, int limit, int expectedStates)
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 5, MutationRate = 1.0 };

        AssertOperatorBudget(problem, algorithm, algorithm.Mutator, budget, limit, expectedStates);
    }

    private static void AssertOperatorBudget<TOperation>(
        TestFunctionProblem problem,
        GeneticAlgorithm<RealVector> algorithm,
        IOperator<TOperation, RealVector> @operator,
        BudgetKind budget,
        int limit,
        int expectedStates)
        where TOperation : IOperation<TOperation>
    {
        IAlgorithm<RealVector, PopulationState<RealVector>> limited = budget switch
        {
            BudgetKind.OperatorInvocations => algorithm.LimitedToInvocations(@operator, limit),
            BudgetKind.OperatorCandidates => algorithm.LimitedToCandidates(@operator, limit),
            BudgetKind.OperatorDuration => algorithm.LimitedToDuration(@operator, TimeSpan.FromSeconds(limit)),
            _ => throw new ArgumentOutOfRangeException(nameof(budget))
        };
        var random = RandomNumberGenerator.Create(42);
        var cancellation = TestContext.Current.CancellationToken;
        var results = budget == BudgetKind.OperatorDuration
            ? limited.RunStreamingWithTime(problem, random, new AdvancingTimeProvider(TimeSpan.FromSeconds(2)), ct: cancellation)
            : limited.RunStreaming(problem, random, ct: cancellation);

        results.Count().ShouldBe(expectedStates);
    }

    // One counter counts the evaluator where it is attached and the mutator where it is placed explicitly, and the
    // terminator reads that one run result.
    [Fact]
    public void AfterOperatorCountTerminator_CanUseSharedCounterAcrossObservedOperators()
    {
        var problem = CreateProblem();
        var baseAlgorithm = CreateAlgorithm(problem);
        var counter = new Counter();
        var algorithm = baseAlgorithm with
        {
            MaximumGenerations = 5,
            MutationRate = 1.0,
            Mutator = baseAlgorithm.Mutator.Counted(counter)
        };
        var externallyStoppedAlgorithm = algorithm.TerminatedBy(AfterOperatorCountTerminator.For(problem, counter, maximumCount: 3));

        var run = externallyStoppedAlgorithm.CreateRun(problem, RandomNumberGenerator.Create(42), [baseAlgorithm.Evaluator.Invocations.Counting(counter)]);
        var results = run.Stream(cancellationToken: TestContext.Current.CancellationToken).ToList();

        results.Count.ShouldBe(2);
        run.Result(counter).CurrentCount.ShouldBe(3);
    }

    // Nonpositive class: zero and a negative limit. The budget theories cover positive limits.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AfterOperatorCountTerminator_IsImmediatelyTerminal_WhenMaximumCountIsNotPositive(int maximumCount)
    {
        var counter = new Counter();
        var terminator = new AfterOperatorCountTerminator<RealVector>(counter, maximumCount);

        IsTerminal(terminator, ResolutionScope.Create()).ShouldBeTrue();
    }

    [Fact]
    public void AfterOperatorDurationTerminator_IsTerminalAtMaximumDuration()
    {
        var duration = new Duration();
        var scope = ResolutionScope.Create();
        var terminator = new AfterOperatorDurationTerminator<RealVector>(
            duration,
            maximumDuration: TimeSpan.FromSeconds(2));

        scope.Results.Result(duration).AddDuration(TimeSpan.FromSeconds(1));
        IsTerminal(terminator, scope).ShouldBeFalse();

        scope.Results.Result(duration).AddDuration(TimeSpan.FromSeconds(1));
        IsTerminal(terminator, scope).ShouldBeTrue();
    }

    [Fact]
    public void AfterOperatorDurationTerminator_IsImmediatelyTerminal_WhenMaximumDurationIsNotPositive()
    {
        var duration = new Duration();
        var scope = ResolutionScope.Create();

        IsTerminal(new AfterOperatorDurationTerminator<RealVector>(duration, TimeSpan.Zero), scope).ShouldBeTrue();
        IsTerminal(new AfterOperatorDurationTerminator<RealVector>(duration, TimeSpan.FromTicks(-1)), scope).ShouldBeTrue();
    }

    private static bool IsTerminal(IOperator<Termination, RealVector> terminator, ResolutionScope scope)
    {
        var problem = CreateProblem();
        var executor = scope.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, SingleSolutionState<RealVector>>(problem).Resolve(terminator);
        var state = SingleSolutionState.From(new RealVector(0.0), new ObjectiveVector(0));
        return executor.IsTerminalState(state, RandomNumberGenerator.Create(42));
    }

    public enum BudgetKind
    {
        OperatorInvocations,
        OperatorDuration,
        AlgorithmDuration,
        OperatorCandidates
    }

    // A nonpositive limit is already reached by the first state, even before crossover reports any candidate work.
    [Theory]
    [InlineData(BudgetKind.OperatorInvocations, 0)]
    [InlineData(BudgetKind.OperatorInvocations, -1)]
    [InlineData(BudgetKind.OperatorCandidates, 0)]
    [InlineData(BudgetKind.OperatorCandidates, -1)]
    [InlineData(BudgetKind.OperatorDuration, 0)]
    [InlineData(BudgetKind.OperatorDuration, -1)]
    [InlineData(BudgetKind.AlgorithmDuration, 0)]
    [InlineData(BudgetKind.AlgorithmDuration, -1)]
    public void RunStreaming_WithNonpositiveBudget_StopsAfterFirstState(BudgetKind budget, int limit)
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem);

        IAlgorithm<RealVector, PopulationState<RealVector>> budgeted = budget switch
        {
            BudgetKind.OperatorInvocations => new OperatorCountBudgetAlgorithm<RealVector, PopulationState<RealVector>>(
                algorithm.Counting(algorithm.Evaluator, out var calls), calls, limit),
            BudgetKind.OperatorCandidates => algorithm.LimitedToCandidates(algorithm.Crossover, limit),
            BudgetKind.OperatorDuration => new OperatorDurationBudgetAlgorithm<RealVector, PopulationState<RealVector>>(
                algorithm.Timing(algorithm.Evaluator, out var time), time, TimeSpan.FromTicks(limit)),
            BudgetKind.AlgorithmDuration => new AlgorithmDurationBudgetAlgorithm<RealVector, PopulationState<RealVector>>
            {
                Algorithm = algorithm,
                MaximumDuration = TimeSpan.FromTicks(limit)
            },
            _ => throw new ArgumentOutOfRangeException(nameof(budget))
        };

        budgeted.RunStreaming(problem, RandomNumberGenerator.Create(42), ct: TestContext.Current.CancellationToken).Count().ShouldBe(1);
    }

    [Fact]
    public void OperatorBudget_KeepsAnalysisObservationsOnTheCountedOperator()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with
        {
            MaximumGenerations = 3
        };
        var withoutBudget = new EvaluationObservingAnalyzer(algorithm.Evaluator);
        var withBudget = new EvaluationObservingAnalyzer(algorithm.Evaluator);

        algorithm.CreateRun(problem, RandomNumberGenerator.Create(42), [withoutBudget])
                 .Complete(cancellationToken: TestContext.Current.CancellationToken);
        algorithm.LimitedToCandidates(algorithm.Evaluator, maximumCandidates: 1000)
                 .CreateRun(problem, RandomNumberGenerator.Create(42), [withBudget])
                 .Complete(cancellationToken: TestContext.Current.CancellationToken);

        withoutBudget.ObservedCandidates.ShouldBe(15);
        withBudget.ObservedCandidates.ShouldBe(withoutBudget.ObservedCandidates);
    }

    /// <summary>
    /// Analyzed first, then limited, a budget measures the operator it limits and not the analyzer watching that
    /// operator, because the budget's wrapper sits closer to the operator. Were it the other way round, the recording
    /// work would be charged to the budget and attaching an analyzer would shorten the run. Here only the observation
    /// advances the clock, each time by more than the whole budget.
    /// </summary>
    [Fact]
    public void ADurationBudget_WrapsTheOperatorRatherThanTheAnalyzerObservingIt()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 3 };
        var clock = new ManualTimeProvider();
        var slowObservation = algorithm.Evaluator.Invocations.Observing(_ => clock.Advance(TimeSpan.FromMinutes(1)));
        var unbudgeted = algorithm.RunStreaming(problem, RandomNumberGenerator.Create(42), ct: TestContext.Current.CancellationToken).Count();

        var budgeted = algorithm.Substitute(slowObservation)
            .LimitedToDuration(algorithm.Evaluator, TimeSpan.FromSeconds(30))
            .RunStreamingWithTime(problem, RandomNumberGenerator.Create(42), clock, ct: TestContext.Current.CancellationToken).Count();

        budgeted.ShouldBe(unbudgeted);
    }

    /// <summary>
    /// The opposite placement: limited first, then analyzed, the observation sits inside the budget's timer, so the budget
    /// measures the observer. Only the observation advances the clock, by one minute for the single evaluation of the
    /// first state, which exceeds the budget.
    /// </summary>
    [Fact]
    public void ADurationBudgetAppliedBeforeTheAnalysis_IncludesTheObserversTime()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 3 };
        var clock = new ManualTimeProvider();
        var slowObservation = algorithm.Evaluator.Invocations.Observing(_ => clock.Advance(TimeSpan.FromMinutes(1)));
        var limited = algorithm.LimitedToDuration(algorithm.Evaluator, TimeSpan.FromSeconds(30));

        var run = new AlgorithmRun<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>(
            limited.Substitute(slowObservation), problem, RandomNumberGenerator.Create(42), clock);

        run.Stream(cancellationToken: TestContext.Current.CancellationToken).Count().ShouldBe(1);
        run.Result(limited.Duration).CurrentDuration.ShouldBe(TimeSpan.FromMinutes(1));
    }

    /// <summary>
    /// The counterpart: the analyzer still observes everything the budget's wrapper passes through, so ordering them
    /// does not cost the observation.
    /// </summary>
    [Fact]
    public async Task ADurationBudget_DoesNotHideTheOperatorFromAnAnalyzer()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem) with { MaximumGenerations = 3 };
        var withoutBudget = Analyzer.BestSoFar(algorithm.Evaluator);
        var withBudget = Analyzer.BestSoFar(algorithm.Evaluator);

        var unbudgeted = algorithm.CreateRun(problem, RandomNumberGenerator.Create(42), [withoutBudget]);
        await unbudgeted.CompleteAsync(cancellationToken: TestContext.Current.CancellationToken);

        var budgeted = new AlgorithmRun<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>(
            algorithm.LimitedToDuration(algorithm.Evaluator, TimeSpan.FromSeconds(30)).Substitute(withBudget),
            problem, RandomNumberGenerator.Create(42), new AdvancingTimeProvider(TimeSpan.FromMilliseconds(1)));
        await budgeted.CompleteAsync(cancellationToken: TestContext.Current.CancellationToken);

        budgeted.Result(withBudget).Count.ShouldBe(unbudgeted.Result(withoutBudget).Count);
    }

    private static TestFunctionProblem CreateProblem()
    {
        return new TestFunctionProblem(new SphereFunction(dimension: 3));
    }

    private static GeneticAlgorithm<RealVector> CreateAlgorithm(
        TestFunctionProblem problem)
    {
        return new GeneticAlgorithm<RealVector>
        {
            PopulationSize = 5,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(0.1, 0.1),
            MutationRate = 0.5,
            Selector = RandomSelector.For(problem),
            Elites = 0
        };
    }

    /// <summary>
    /// Counts the candidates evaluated by one evaluator, so that a run can assert the observation was installed even
    /// when a budget algorithm wraps the same evaluator.
    /// </summary>
    private sealed class EvaluationObservingAnalyzer
        : ISubstitution
    {
        private readonly ISubstitution observing;

        public int ObservedCandidates { get; private set; }

        public EvaluationObservingAnalyzer(IOperator<Evaluation, RealVector> evaluator)
        {
            observing = evaluator.Invocations.Observing(Record);
        }

        public IReadOnlyList<Substitution> Expand() => observing.Expand();

        public void Record(EvaluationObservation<RealVector> observation) =>
            ObservedCandidates += observation.ObjectiveVectors.Count;
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private long timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => timestamp;

        public void Advance(TimeSpan duration)
        {
            timestamp += duration.Ticks;
        }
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

    private sealed record RecordingPopulationTerminator(int StopOnCheckedStateCount)
        : StatelessTerminator<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>
    {
        public int CheckedStateCount { get; private set; }
        public bool HasTerminated { get; private set; }

        public override bool IsTerminalState(
            PopulationState<RealVector> state,
            IRandomNumberGenerator random,
            BoundedRealVectorSearchSpace searchSpace,
            TestFunctionProblem problem)
        {
            CheckedStateCount++;
            HasTerminated = CheckedStateCount >= StopOnCheckedStateCount;
            return HasTerminated;
        }
    }
}
