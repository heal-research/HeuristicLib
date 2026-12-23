using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Interceptors;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Operators.Terminators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Algorithms.Evolutionary;

public class OffspringSelectionGeneticAlgorithmTests
{
    [Fact]
    public void ReevaluationRefreshesParentsOnceAcrossBatchesAndElitism()
    {
        var algorithm = Algorithm([10, 20], [30, 5, 40, 6]) with
        {
            Reevaluation = Trigger.EveryIteration(),
            MaximumGenerations = 1,
            Elites = 1
        };
        var initial = new OffspringSelectionState<double>
        {
            Population = Population.From([10.0, 20.0], [new ObjectiveVector(2), new ObjectiveVector(1)])
        };
        var batches = new List<double[]>();
        var observed = algorithm.Substitute(algorithm.Evaluator.Invocations.Observing(call => batches.Add([.. call.Candidates])));
        var result = observed.RunToCompletion(new ScalarProblem(), RandomNumberGenerator.Create(42), initialState: initial, cancellationToken: TestContext.Current.CancellationToken);

        result.AttemptedOffspring.ShouldBe(4);
        result.SuccessfulOffspring.ShouldBe(2);
        result.Population.Candidates.ShouldBe([10.0, 5.0]);
        batches.Count.ShouldBe(3);
        batches[0].ShouldBe([10.0, 20.0]);
        initial.Population.EvaluatedCandidates[0].ObjectiveVector[0].ShouldBe(2);
    }

    [Fact]
    public void RepeatedBatchesAccumulateSuccessesAndCountEveryAttempt()
    {
        var algorithm = Algorithm([10, 20], [30, 5, 40, 6]);
        var calls = new List<int>();
        var run = algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(42),
            [algorithm.Evaluator.Invocations.Observing(call => calls.Add(call.Candidates.Count))], cancellationToken: TestContext.Current.CancellationToken);
        var result = run.Complete();

        result.Population.Candidates.ShouldBe([5.0, 6.0]);
        result.AttemptedOffspring.ShouldBe(4);
        result.SuccessfulOffspring.ShouldBe(2);
        result.SelectionPressure.ShouldBe(2);
        result.SuccessRatio.ShouldBe(1);
        calls.ShouldBe([2, 2, 2]);
    }

    [Theory]
    [InlineData(ObjectiveDirection.Minimize, 0, 19, true)]
    [InlineData(ObjectiveDirection.Minimize, 0.5, 15, false)]
    [InlineData(ObjectiveDirection.Minimize, 0.5, 14, true)]
    [InlineData(ObjectiveDirection.Minimize, 1, 10, false)]
    [InlineData(ObjectiveDirection.Minimize, 1, 9, true)]
    [InlineData(ObjectiveDirection.Maximize, 0, 11, true)]
    [InlineData(ObjectiveDirection.Maximize, 0.5, 15, false)]
    [InlineData(ObjectiveDirection.Maximize, 0.5, 16, true)]
    [InlineData(ObjectiveDirection.Maximize, 1, 20, false)]
    [InlineData(ObjectiveDirection.Maximize, 1, 21, true)]
    public void ComparisonUsesDirectionAndStrictInterpolatedThreshold(ObjectiveDirection direction, double factor, double child, bool success)
    {
        var algorithm = Algorithm([10, 20], [child]) with { ComparisonFactor = factor, MaximumSelectionPressure = 1 };
        var result = Run(algorithm, direction)[^1];
        result.SuccessfulOffspring.ShouldBe(success ? 2 : 0);
    }

    [Fact]
    public void ParentAssociationUsesEachSelectedPairRatherThanPopulationOrValueLookup()
    {
        var algorithm = Algorithm([10, 20, 100, 200], [50, 50, 5, 90]) with
        {
            OffspringBatchSize = 4,
            MaximumSelectionPressure = 1
        };
        var result = Run(algorithm)[^1];
        result.SuccessfulOffspring.ShouldBe(3);
        result.Population.Candidates.ShouldBe([50.0, 5.0, 90.0, 50.0]);
    }

    [Fact]
    public void ComparisonOccursAfterMutationAndRefinementWithOneEvaluationPerAttempt()
    {
        var algorithm = Algorithm([10, 20], [30]) with
        {
            Mutator = new OffsetMutator(-15),
            Refiner = new OffspringRefiner(),
            MutationRate = 1,
            MaximumSelectionPressure = 1
        };
        var states = Run(algorithm);
        states[0].Population.Candidates.ShouldBe([10.0, 20.0]);
        states[1].Population.Candidates.ShouldBe([5.0, 5.0]);
        states[1].SuccessfulOffspring.ShouldBe(2);
    }

    // Parents 10 and 20. Mutation adds the offset, and only the quality the comparison sees decides success.
    [Theory]
    [InlineData(false, 5, 100, 0)]
    [InlineData(true, 5, 100, 2)]
    [InlineData(false, 30, -25, 2)]
    [InlineData(true, 30, -25, 0)]
    public void ComparingBeforeMutationJudgesTheCrossoverResultButKeepsTheMutatedOffspring(bool beforeMutation, double child, double offset, int successes)
    {
        var algorithm = Algorithm([10, 20], [child]) with
        {
            CompareBeforeMutation = beforeMutation,
            Mutator = new OffsetMutator(offset),
            MutationRate = 1,
            MaximumSelectionPressure = 1
        };
        var result = Run(algorithm)[^1];

        result.SuccessfulOffspring.ShouldBe(successes);
        result.Population.Candidates.ShouldBe([child + offset, child + offset]);
        result.Population.EvaluatedCandidates.Select(x => x.ObjectiveVector[0]).ShouldBe([child + offset, child + offset]);
    }

    [Fact]
    public void ComparingBeforeMutationReevaluatesOnlyTheMutatedOffspringAndKeepsTheirEarlierResult()
    {
        // Parents 10 and 20. The crossover result 5 succeeds before mutation and 105 would not; 30 fails either way.
        var algorithm = Algorithm([10, 20], [5, 30]) with
        {
            CompareBeforeMutation = true,
            Mutator = new OffsetMutator(100),
            MutationRate = 0.5,
            SuccessRatio = 0
        };
        var evaluated = new Counter();
        var run = algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(MixedMutationSeed),
            [algorithm.Evaluator.Invocations.CountingCandidates(evaluated)], cancellationToken: TestContext.Current.CancellationToken);
        var result = run.Complete();

        result.Population.Candidates.ShouldBe([105.0, 30.0]);
        result.Population.EvaluatedCandidates.Select(x => x.ObjectiveVector[0]).ShouldBe([105.0, 30.0]);
        result.SuccessfulOffspring.ShouldBe(1);
        run.Result(evaluated).CurrentCount.ShouldBe(2 + 2 + 1);
    }

    [Fact]
    public void ASelectorThatReturnsFewerParentsShrinksTheBatch()
    {
        var algorithm = Algorithm([10, 20], [5]) with { Selector = new BestSelector<double>(), OffspringBatchSize = 100 };
        var batches = new List<int>();
        var run = algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(42),
            [algorithm.Crossover.Invocations.Observing(call => batches.Add(call.Offspring.Count))], cancellationToken: TestContext.Current.CancellationToken);
        var result = run.Complete();

        result.Population.Candidates.ShouldBe([5.0, 5.0]);
        batches.ShouldBe([1, 1]);
    }

    [Fact]
    public void TheLargestBatchAsksForAsManyParentsAsACountCanHold()
    {
        var algorithm = Algorithm([10, 20], [5]) with { Selector = new BestSelector<double>(), OffspringBatchSize = int.MaxValue };
        var requested = new List<int>();
        algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(42), [algorithm.Selector.Invocations.Observing(call => requested.Add(call.Count))], cancellationToken: TestContext.Current.CancellationToken)
            .Complete();

        requested.ShouldBe([int.MaxValue - 1, int.MaxValue - 1]);
    }

    [Fact]
    public void ASelectorWithoutAPairOfParentsIsReported()
    {
        var algorithm = Algorithm([10, 20], [5]) with { Selector = new BestSelector<double>(), PopulationSize = 1 };
        var initial = new OffspringSelectionState<double> { Population = Population.From([EvaluatedCandidate.From(10.0, new ObjectiveVector(10.0))]) };

        Should.Throw<InvalidOperationException>(() => algorithm.RunToCompletion(new ScalarProblem(), RandomNumberGenerator.Create(42),
            initialState: initial, cancellationToken: TestContext.Current.CancellationToken)).Message.ShouldContain("no pair");
    }

    // Initialization refines and evaluates the two members once, and each generation compares two offspring.
    [Theory]
    [InlineData(false, 0, 2, 4)]
    [InlineData(false, 1, 2, 4)]
    [InlineData(true, 0, 2, 4)]
    [InlineData(true, 1, 3, 6)]
    public void ComparingBeforeMutationRefinesAndEvaluatesMutatedOffspringTwice(bool beforeMutation, double mutationRate, int refinerCalls, int evaluations)
    {
        var algorithm = Algorithm([10, 20], [15]) with
        {
            CompareBeforeMutation = beforeMutation,
            Refiner = new OffspringRefiner(),
            MutationRate = mutationRate
        };
        var refinements = new Counter();
        var evaluated = new Counter();
        var run = algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(42),
            [algorithm.Refiner.Invocations.Counting(refinements), algorithm.Evaluator.Invocations.CountingCandidates(evaluated)], cancellationToken: TestContext.Current.CancellationToken);
        var result = run.Complete();

        // The refiner turns the crossover result 15 into 5, which beats both parents.
        result.SuccessfulOffspring.ShouldBe(2);
        run.Result(refinements).CurrentCount.ShouldBe(refinerCalls);
        run.Result(evaluated).CurrentCount.ShouldBe(evaluations);
    }

    [Fact]
    public void UnsuccessfulAllowanceIsAdmittedInEncounterOrder()
    {
        var algorithm = Algorithm([10, 20, 10, 20], [30, 5, 40, 6, 7, 8]) with
        {
            SuccessRatio = 0.5,
            OffspringBatchSize = 6
        };
        var result = Run(algorithm)[^1];
        result.Population.Candidates.ShouldBe([30.0, 5.0, 40.0, 6.0]);
        result.SuccessfulOffspring.ShouldBe(2);
    }

    [Fact]
    public void AGenerationAtThePressureLimitIsFilledWithTheNextOffspring()
    {
        // The limit is five attempts, so the sixth and seventh offspring fill the population.
        var algorithm = Algorithm([10, 20], [30, 40, 50, 60, 70, 80, 90, 100, 110]) with
        {
            MaximumGenerations = null,
            MaximumSelectionPressure = 2.5,
            OffspringBatchSize = 3
        };
        var counts = new List<int>();
        var run = algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(42),
            [algorithm.Crossover.Invocations.Observing(call => counts.Add(call.Offspring.Count))], cancellationToken: TestContext.Current.CancellationToken);
        var result = run.Complete();
        result.Population.Candidates.ShouldBe([80.0, 90.0]);
        result.AttemptedOffspring.ShouldBe(7);
        result.SuccessfulOffspring.ShouldBe(0);
        result.SelectionPressure.ShouldBe(3.5);
        result.SelectionPressureLimitReached.ShouldBeTrue();
        result.Generation.ShouldBe(1);
        counts.ShouldBe([3, 3, 3]);
    }

    [Theory]
    [InlineData(ObjectiveDirection.Minimize, 10, 50, 30)]
    [InlineData(ObjectiveDirection.Maximize, 20, 30, 50)]
    public void ElitesReplaceWorstOffspringInsteadOfTruncatingEncounterOrder(ObjectiveDirection direction, double elite, double first, double retained)
    {
        var algorithm = Algorithm([10, 20], [first, retained]) with { Elites = 1, SuccessRatio = 0 };
        var result = Run(algorithm, direction)[^1];
        result.Population.Candidates.ShouldBe([elite, retained]);
        result.AttemptedOffspring.ShouldBe(2);
    }

    [Fact]
    public void OffspringCreatedAfterThePopulationIsFullAreNotCounted()
    {
        var result = Run(Algorithm([10, 20], [1]) with { OffspringBatchSize = 5, MaximumSelectionPressure = 2 })[^1];

        result.AttemptedOffspring.ShouldBe(2);
        result.SuccessfulOffspring.ShouldBe(2);
        result.SelectionPressureLimitReached.ShouldBeFalse();
    }

    [Fact]
    public void ReachingThePressureLimitEndsTheRunEvenWithEnoughSuccesses()
    {
        var states = Run(Algorithm([10, 20], [1]) with { MaximumSelectionPressure = 1, MaximumGenerations = 10 });

        states.Count.ShouldBe(2);
        states[1].SuccessRatio.ShouldBe(1);
        states[1].SelectionPressureLimitReached.ShouldBeTrue();
    }

    [Fact]
    public void ThePressureLimitIsReachedAtTheReportedPressure()
    {
        // Ten failures and then a hundred successes fill the population at 110 attempts, but 1.1 * 100 lies above 110.
        var algorithm = Algorithm([.. Enumerable.Repeat(10.0, 100)], [.. Enumerable.Repeat(30.0, 10), .. Enumerable.Repeat(1.0, 100)]) with
        {
            MaximumSelectionPressure = 1.1,
            OffspringBatchSize = 1
        };
        var result = Run(algorithm)[^1];

        result.SelectionPressure.ShouldBe(1.1);
        result.SelectionPressureLimitReached.ShouldBeTrue();
    }

    [Fact]
    public void RegularBudgetCountsInnerBatchesButStopsAtGenerationBoundary()
    {
        var algorithm = Algorithm([10, 20], [30, 5, 40, 6]) with { MaximumGenerations = 10 };
        // Initialization evaluates two candidates in one call, and the generation four more in two calls. A budget of four
        // calls would allow another generation.
        var states = algorithm.LimitedToCandidates(algorithm.Evaluator, 4)
            .RunStreaming(new ScalarProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();
        states.Count.ShouldBe(2);
        states[1].AttemptedOffspring.ShouldBe(4);
    }

    [Fact]
    public void ReusingConfigurationProducesIndependentStateAndStableSnapshots()
    {
        var algorithm = Algorithm([10, 20], [30, 5, 40, 6]);
        var first = Run(algorithm);
        var second = Run(algorithm);
        first.ShouldBe(second);
        first[0].Population.Candidates.ShouldBe([10.0, 20.0]);
        first[0].AttemptedOffspring.ShouldBe(0);
    }

    [Fact]
    public void StartingFromAStateContinuesItsScheduleWithFreshOperators()
    {
        var algorithm = Algorithm([10, 20], [1, 2, 3, 4, 5, 6]) with
        {
            MaximumGenerations = 4,
            SuccessRatio = 0,
            ComparisonFactor = new LinearComparisonFactor(0, 1)
        };
        var snapshot = Run(algorithm)[2];
        snapshot.Generation.ShouldBe(2);
        snapshot.ComparisonFactor.ShouldBe(0.5);
        snapshot.Population.Candidates.ShouldBe([3.0, 4.0]);

        var creationCalls = new Counter();
        var run = algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(42),
            [algorithm.Creator.Invocations.Counting(creationCalls)], cancellationToken: TestContext.Current.CancellationToken);
        var states = run.Stream(initialState: snapshot).ToList();

        run.Result(creationCalls).CurrentCount.ShouldBe(0);
        states.Select(state => state.Generation).ShouldBe([3, 4, 5, 6]);
        states.Select(state => state.ComparisonFactor).ShouldBe([1.0, 1.0, 1.0, 1.0]);
        states[0].AttemptedOffspring.ShouldBe(2);
        states[0].Population.Candidates.ShouldBe([1.0, 2.0]);
    }

    [Fact]
    public async Task PauseResumeRetainsScheduleAndStatefulOperatorPosition()
    {
        var algorithm = Algorithm([10, 20], [1, 2, 3, 4, 5, 6]) with
        {
            MaximumGenerations = 4,
            SuccessRatio = 0,
            ComparisonFactor = new LinearComparisonFactor(0, 1)
        };
        var run = algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        await using (var first = run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            (await first.MoveNextAsync()).ShouldBeTrue();
            (await first.MoveNextAsync()).ShouldBeTrue();
            first.Current.ComparisonFactor.ShouldBe(0);
        }
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        var remaining = run.Stream().ToList();
        remaining.Select(x => x.ComparisonFactor).ShouldBe([0.5, 1.0]);
        remaining[^1].Population.Candidates.ShouldBe([5.0, 6.0]);
    }

    [Fact]
    public void EveryConfiguredExternalRoleParticipatesInObservationCountingAndTiming()
    {
        var algorithm = Algorithm([10, 20], [30, 5, 40, 6]) with
        {
            Evaluator = new RandomizedEvaluator(),
            Refiner = new OffspringRefiner(),
            MutationRate = 1,
            Terminator = new OneGenerationTerminator(),
            MaximumGenerations = null
        };
        var counters = new List<Counter>();
        var substitutions = new List<ISubstitution>();
        var observations = new int[7];

        void Inspect<TOperation, TObservation>(InvocationSource<TOperation, double, TObservation> source, int index)
            where TOperation : IOperation<TOperation>
            where TObservation : IInvocationObservation<TOperation, double, TObservation>
        {
            var counter = new Counter();
            counters.Add(counter);
            substitutions.Add(source.Counting(counter));
            substitutions.Add(source.Timing(new Duration()));
            substitutions.Add(source.Observing(_ => observations[index]++));
        }
        Inspect(algorithm.Creator.Invocations, 0);
        Inspect(algorithm.Selector.Invocations, 1);
        Inspect(algorithm.Crossover.Invocations, 2);
        Inspect(algorithm.Mutator.Invocations, 3);
        Inspect(algorithm.Refiner.Invocations, 4);
        Inspect(algorithm.Evaluator.Invocations, 5);
        Inspect(algorithm.Terminator.Invocations, 6);
        var run = algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(42), substitutions, cancellationToken: TestContext.Current.CancellationToken);
        var result = run.Complete();
        result.Generation.ShouldBe(1);
        counters.Select(x => run.Result(x).CurrentCount).ShouldBe([1, 2, 2, 2, 3, 3, 2]);
        observations.ShouldBe([1, 2, 2, 2, 3, 3, 2]);
    }

    [Fact]
    public void ConcurrentEvaluationPreservesLogicalRandomAssignment()
    {
        var algorithm = Algorithm([10, 20], [1, 2]) with { Evaluator = new RandomizedEvaluator() };
        var sequential = Run(algorithm);
        var concurrent = Run(algorithm with { Evaluator = new RandomizedEvaluator { MaxDegreeOfParallelism = 2 } });
        sequential.ShouldBe(concurrent);
    }

    [Fact]
    public void CancellationBetweenStatesPreventsNextGeneration()
    {
        using var cancellation = new CancellationTokenSource();
        using var states = Algorithm([10, 20], [5]).RunStreaming(new ScalarProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token).GetEnumerator();
        states.MoveNext().ShouldBeTrue();
        cancellation.Cancel();
        Should.Throw<OperationCanceledException>(() => states.MoveNext());
    }

    // No offspring succeeds and nothing limits the pressure, so the first generation never fills. None of the operators
    // reads the token, so only the algorithm can stop before the next batch.
    [Fact]
    public void CancelingTheRunEndsAGenerationThatNeverFills()
    {
        using var cancellation = new CancellationTokenSource();
        var algorithm = Algorithm([10, 20], [30]) with { MaximumSelectionPressure = null, Evaluator = new TokenIgnoringEvaluator() };
        var evaluations = 0;
        var run = algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(42), [algorithm.Evaluator.Invocations.Observing(_ =>
        {
            // The initial population, then two batches. A further call would loop forever without the check.
            if (++evaluations == 3)
                cancellation.Cancel();
            else if (evaluations > 3)
                throw new InvalidOperationException("A batch started after the run was canceled.");
        })], cancellationToken: cancellation.Token);

        Should.Throw<OperationCanceledException>(() => run.Complete());

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        evaluations.ShouldBe(3);
    }

    [Fact]
    public void DerivedRampUsesReproductiveGenerationsAndIncludesBothEndpoints()
    {
        var algorithm = Algorithm([10, 20], [1]) with
        {
            ComparisonFactor = new LinearComparisonFactor(0, 1),
            MaximumGenerations = 4,
            SuccessRatio = 0
        };
        Run(algorithm).Skip(1).Select(x => x.ComparisonFactor).ShouldBe([0.0, 0.5, 1.0]);
    }

    // Parents 10 and 20 with the offspring 15, which beats the worse parent but not the better one.
    [Theory]
    [InlineData(0, 0.0, 2)]
    [InlineData(1, 1.0, 0)]
    public void TheRampComparesEachGenerationWithItsOwnFactor(int generation, double factor, int successes)
    {
        var algorithm = Algorithm([10, 20], [15]) with
        {
            ComparisonFactor = new LinearComparisonFactor(0, 1),
            MaximumGenerations = 3,
            MaximumSelectionPressure = 1
        };
        var parents = new OffspringSelectionState<double>
        {
            Population = Population.From([EvaluatedCandidate.From(10.0, new ObjectiveVector(10.0)), EvaluatedCandidate.From(20.0, new ObjectiveVector(20.0))]),
            Generation = generation
        };
        var result = algorithm.RunStreaming(new ScalarProblem(), RandomNumberGenerator.Create(42), parents, TestContext.Current.CancellationToken).First();

        result.ComparisonFactor.ShouldBe(factor);
        result.SuccessfulOffspring.ShouldBe(successes);
    }

    [Fact]
    public void ANumberConvertsToAFixedFactor()
    {
        ComparisonFactor integer = 1;
        ComparisonFactor fraction = 0.5;

        integer.ShouldBe(new FixedComparisonFactor(1));
        fraction.GetValue(generation: 7, maximumOffspringGenerations: null).ShouldBe(0.5);
    }

    // generations: the end value for generations <= 1; otherwise equal steps from the first to the last, then the end value
    [Theory]
    [InlineData(int.MinValue, 0, 0.7)]
    [InlineData(0, 0, 0.7)]
    [InlineData(1, 0, 0.7)]
    [InlineData(2, 0, 0.1)]
    [InlineData(2, 1, 0.7)]
    [InlineData(3, 2, 0.7)]
    [InlineData(3, 3, 0.7)]
    public void ALinearFactorReachesItsEndInTheLastGeneration(int generations, int generation, double expected)
    {
        new LinearComparisonFactor(0.1, 0.7, generations).GetValue(generation, maximumOffspringGenerations: null).ShouldBe(expected);
        new LinearComparisonFactor(0.1, 0.7).GetValue(generation, maximumOffspringGenerations: generations).ShouldBe(expected);
    }

    [Fact]
    public void ALinearFactorReturnsItsEndsAsGiven()
    {
        new LinearComparisonFactor(0, double.PositiveInfinity, 2).GetValue(0, null).ShouldBe(0);
        new LinearComparisonFactor(double.NaN, 1, 2).GetValue(1, null).ShouldBe(1);
    }

    [Fact]
    public void OnlyARampWithoutItsOwnGenerationsRequiresAGenerationLimit()
    {
        new LinearComparisonFactor(0, 1).RequiresGenerationLimit.ShouldBeTrue();
        new LinearComparisonFactor(0, 1, Generations: 5).RequiresGenerationLimit.ShouldBeFalse();
        new LinearComparisonFactor(0.5, 0.5).RequiresGenerationLimit.ShouldBeFalse();
        new FixedComparisonFactor(1).RequiresGenerationLimit.ShouldBeFalse();
        new LinearComparisonFactor(0.5, 0.5).GetValue(generation: 3, maximumOffspringGenerations: null).ShouldBe(0.5);
        Should.Throw<ArgumentNullException>(() => new LinearComparisonFactor(0, 1).GetValue(generation: 0, maximumOffspringGenerations: null));
    }

    // Parents 10 and 20: a factor of 1.5 asks for 5, a factor of -0.5 for 25.
    [Theory]
    [InlineData(1.5, 5, false)]
    [InlineData(1.5, 4, true)]
    [InlineData(-0.5, 25, false)]
    [InlineData(-0.5, 24, true)]
    [InlineData(double.NaN, 1, false)]
    [InlineData(double.NegativeInfinity, 1000, true)]
    [InlineData(double.PositiveInfinity, -1000, false)]
    public void AFactorOutsideTheUnitIntervalExtendsTheThresholdBeyondTheParents(double factor, double child, bool success)
    {
        var algorithm = Algorithm([10, 20], [child]) with { ComparisonFactor = factor, MaximumSelectionPressure = 1 };
        Run(algorithm)[^1].SuccessfulOffspring.ShouldBe(success ? 2 : 0);
    }

    // Parents 1e308 and 9e307 at a factor of 2 ask for 8e307, although weighting them overflows. Parents 1e308 and 0
    // ask for -1e308, although doubling their difference overflows. Parents 2^53 and 1 - 2^53 have the midpoint 0.5,
    // although their difference rounds to -2^54.
    [Theory]
    [InlineData(1e308, 9e307, 2, 9e307, false)]
    [InlineData(1e308, 9e307, 2, 7e307, true)]
    [InlineData(1e308, 0, 2, -9e307, false)]
    [InlineData(1e308, 0, 2, -1.1e308, true)]
    [InlineData(9007199254740992.0, -9007199254740991.0, 0.5, 0.5, false)]
    [InlineData(9007199254740992.0, -9007199254740991.0, 0.5, 0, true)]
    public void ThresholdsNeitherOverflowNorRoundEarly(double parent1, double parent2, double factor, double child, bool success)
    {
        var algorithm = Algorithm([parent1, parent2], [child]) with { ComparisonFactor = factor, MaximumSelectionPressure = 1 };
        Run(algorithm)[^1].SuccessfulOffspring.ShouldBe(success ? 2 : 0);
    }

    [Fact]
    public void ACopyOfEqualParentsNeverSucceeds()
    {
        // Interpolating between the two equal qualities rounds above them.
        const double quality = 0.1;
        const double factor = 0.2;
        double.Lerp(quality, quality, factor).ShouldBeGreaterThan(quality);

        var algorithm = Algorithm([quality, quality], [quality]) with { ComparisonFactor = factor, MaximumSelectionPressure = 1 };
        Run(algorithm)[^1].SuccessfulOffspring.ShouldBe(0);
    }

    [Fact]
    public void MutationCountValidationUsesTheSharedRouter()
    {
        var algorithm = Algorithm([10, 20], [5]) with { Mutator = new MissingMutator(), MutationRate = 1 };
        Should.Throw<InvalidOperationException>(() => Run(algorithm)).Message.ShouldContain("routed choice");
    }

    // NaN counts as infinitely bad. An infinitely bad parent is the threshold for every factor below one.
    [Theory]
    [InlineData(ObjectiveDirection.Minimize, double.NaN, double.PositiveInfinity, 1, 1000, true)]
    [InlineData(ObjectiveDirection.Minimize, double.NaN, double.PositiveInfinity, 1, double.PositiveInfinity, false)]
    [InlineData(ObjectiveDirection.Minimize, double.NaN, double.NaN, 0, double.NaN, false)]
    [InlineData(ObjectiveDirection.Minimize, 10, double.NaN, 1, 9, true)]
    [InlineData(ObjectiveDirection.Minimize, 10, double.NaN, 1, 10, false)]
    [InlineData(ObjectiveDirection.Minimize, 10, double.NaN, 0.5, 1000, true)]
    [InlineData(ObjectiveDirection.Minimize, 10, double.PositiveInfinity, 0, 1000, true)]
    [InlineData(ObjectiveDirection.Minimize, 10, 20, 0, double.NaN, false)]
    [InlineData(ObjectiveDirection.Minimize, 10, 20, 0, double.PositiveInfinity, false)]
    [InlineData(ObjectiveDirection.Minimize, double.PositiveInfinity, double.NegativeInfinity, 0.5, 1000, true)]
    [InlineData(ObjectiveDirection.Maximize, double.NegativeInfinity, double.PositiveInfinity, 0.5, -1000, true)]
    [InlineData(ObjectiveDirection.Minimize, double.PositiveInfinity, double.NegativeInfinity, 1, 1000, false)]
    [InlineData(ObjectiveDirection.Maximize, double.NaN, double.NegativeInfinity, 1, -1000, true)]
    [InlineData(ObjectiveDirection.Maximize, 10, double.NaN, 1, 10, false)]
    [InlineData(ObjectiveDirection.Maximize, 10, double.NaN, 0, -1000, true)]
    [InlineData(ObjectiveDirection.Maximize, 10, 20, 0, double.NaN, false)]
    // An infinitely good quality is the best one, as in every other comparison of qualities.
    [InlineData(ObjectiveDirection.Minimize, 10, 20, 1, double.NegativeInfinity, true)]
    [InlineData(ObjectiveDirection.Minimize, 10, double.NegativeInfinity, 1, 5, false)]
    [InlineData(ObjectiveDirection.Minimize, 10, double.NegativeInfinity, 0, 9, true)]
    [InlineData(ObjectiveDirection.Minimize, 10, double.NegativeInfinity, 0, 10, false)]
    public void FiniteOffspringBeatInfinitelyBadParents(ObjectiveDirection direction, double parent1, double parent2, double factor, double child, bool success)
    {
        var algorithm = Algorithm([parent1, parent2], [child]) with { ComparisonFactor = factor, MaximumSelectionPressure = 1 };
        Run(algorithm, direction)[^1].SuccessfulOffspring.ShouldBe(success ? 2 : 0);
    }

    [Theory]
    [InlineData(ObjectiveDirection.Minimize)]
    [InlineData(ObjectiveDirection.Maximize)]
    public void ElitesPreferFiniteQualitiesToNaN(ObjectiveDirection direction)
    {
        var algorithm = Algorithm([double.NaN, 20], [double.NaN, 30]) with { Elites = 1, SuccessRatio = 0 };
        Run(algorithm, direction)[^1].Population.Candidates.ShouldBe([20.0, 30.0]);
    }

    [Fact]
    public void FractionalQuotaRoundsUpAndKeepsOnlyItsUnsuccessfulAllowance()
    {
        var result = Run(Algorithm([10, 20, 10], [30, 40, 5, 6]) with
        {
            SuccessRatio = 0.5,
            OffspringBatchSize = 2
        })[^1];
        result.Population.Candidates.ShouldBe([30.0, 5.0, 6.0]);
        result.AttemptedOffspring.ShouldBe(4);
    }

    [Fact]
    public void EliteTiesAreStableAndDoNotTriggerReevaluation()
    {
        var algorithm = Algorithm([10, 20], [30, 40]) with
        {
            Evaluator = new ConstantEvaluator(),
            SuccessRatio = 0,
            Elites = 1
        };
        var count = new Counter();
        var run = algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(42),
            [algorithm.Evaluator.Invocations.CountingCandidates(count)], cancellationToken: TestContext.Current.CancellationToken);
        var result = run.Complete();
        result.Population.Candidates.ShouldBe([10.0, 40.0]);
        run.Result(count).CurrentCount.ShouldBe(4);
    }

    // ratio: no successes required for NaN or ratio <= 0; ceil(ratio * size) of the written decimal ratio for
    // 0 < ratio < 1, at least one; all members for ratio >= 1. In binary, 0.07 * 100 and 0.55 * 100 lie above 7 and 55.
    [Theory]
    [InlineData(double.NaN, 4, 0)]
    [InlineData(double.NegativeInfinity, 4, 0)]
    [InlineData(0, 4, 0)]
    [InlineData(Boundaries.JustAboveZero, 4, 1)]
    [InlineData(0.5, 4, 2)]
    [InlineData(0.6, 4, 3)]
    [InlineData(0.07, 100, 7)]
    [InlineData(0.55, 100, 55)]
    [InlineData(0.5000000000000001, 2, 2)]
    [InlineData(Boundaries.JustBelowOne, 4, 4)]
    [InlineData(1, 4, 4)]
    [InlineData(Boundaries.JustAboveOne, 4, 4)]
    [InlineData(double.PositiveInfinity, 4, 4)]
    public void SuccessRatioSetsTheSuccessesAGenerationWaitsFor(double ratio, int populationSize, int required)
    {
        // As many failures as members come first, so the population holds exactly the required successes.
        var algorithm = Algorithm([.. Enumerable.Repeat(10.0, populationSize)], [.. Enumerable.Repeat(30.0, populationSize), .. Enumerable.Repeat(1.0, populationSize)]) with
        {
            SuccessRatio = ratio,
            OffspringBatchSize = 1
        };
        var result = Run(algorithm)[^1];

        result.Population.Candidates.Count(candidate => candidate < 10).ShouldBe(required);
        result.AttemptedOffspring.ShouldBe(populationSize + required);
    }

    // pressure: rejects no offspring for pressure <= 0; ceil(pressure * 2) for pressure > 0; two more fill the population
    [Theory]
    [InlineData(double.NegativeInfinity, 2)]
    [InlineData(0, 2)]
    [InlineData(Boundaries.JustAboveZero, 3)]
    [InlineData(1, 4)]
    [InlineData(Boundaries.JustAboveOne, 5)]
    [InlineData(1.5, 5)]
    public void MaximumSelectionPressureSetsTheAttemptsBeforeEveryOffspringIsAccepted(double pressure, int attempts)
    {
        var result = Run(Algorithm([10, 20], [30]) with { MaximumSelectionPressure = pressure, OffspringBatchSize = 1 })[^1];

        result.AttemptedOffspring.ShouldBe(attempts);
        result.Population.Candidates.ShouldBe([30.0, 30.0]);
        result.SelectionPressureLimitReached.ShouldBeTrue();
    }

    // Pressure: null, positive infinity and NaN never trigger the limit.
    [Theory]
    [InlineData(null)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    public void AnUnreachableSelectionPressureKeepsCreatingOffspring(double? pressure)
    {
        var algorithm = Algorithm([10, 20], [.. Enumerable.Repeat(30.0, 998), 1, 2]) with { MaximumSelectionPressure = pressure };
        var result = Run(algorithm)[^1];

        result.AttemptedOffspring.ShouldBe(1000);
        result.SelectionPressureLimitReached.ShouldBeFalse();
    }

    // batch size: one for size <= 1
    [Theory]
    [InlineData(int.MinValue, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(5, 5)]
    public void OffspringBatchSizeIsAtLeastOne(int batchSize, int expected)
    {
        var algorithm = Algorithm([10, 20], [1]) with { OffspringBatchSize = batchSize };
        var batches = new List<int>();
        algorithm.CreateRun(new ScalarProblem(), RandomNumberGenerator.Create(42), [algorithm.Crossover.Invocations.Observing(call => batches.Add(call.Offspring.Count))], cancellationToken: TestContext.Current.CancellationToken)
            .Complete();

        batches.ShouldAllBe(count => count == expected);
    }

    // elites: none for elites <= 0; the whole previous population for elites >= 2
    [Theory]
    [InlineData(int.MinValue, new[] { 1.0, 2.0 })]
    [InlineData(0, new[] { 1.0, 2.0 })]
    [InlineData(1, new[] { 10.0, 1.0 })]
    [InlineData(2, new[] { 10.0, 20.0 })]
    [InlineData(int.MaxValue, new[] { 10.0, 20.0 })]
    public void ElitesAreCappedAtThePopulation(int elites, double[] expected)
    {
        Run(Algorithm([10, 20], [1, 2]) with { Elites = elites })[^1].Population.Candidates.ShouldBe(expected);
    }

    // elites as a share of the two members: none for NaN or share <= 0; rounded up for share > 0; all for share >= 1
    [Theory]
    [InlineData(double.NaN, new[] { 1.0, 2.0 })]
    [InlineData(-0.5, new[] { 1.0, 2.0 })]
    [InlineData(0, new[] { 1.0, 2.0 })]
    [InlineData(0.05, new[] { 10.0, 1.0 })]
    [InlineData(1, new[] { 10.0, 20.0 })]
    [InlineData(double.PositiveInfinity, new[] { 10.0, 20.0 })]
    public void AShareOfElitesRefersToThePopulationSize(double share, double[] expected)
    {
        Run(Algorithm([10, 20], [1, 2]) with { Elites = share })[^1].Population.Candidates.ShouldBe(expected);
    }

    [Fact]
    public void ElitesOfASmallerInitialPopulationLeaveAFullPopulation()
    {
        var initial = new OffspringSelectionState<double> { Population = Population.From([EvaluatedCandidate.From(10.0, new ObjectiveVector(10.0))]) };
        var algorithm = Algorithm([10, 20, 30], [1, 2, 3]) with { Elites = 2, MaximumGenerations = 1, OffspringBatchSize = 3 };
        var result = algorithm.RunToCompletion(new ScalarProblem(), RandomNumberGenerator.Create(42), initialState: initial, cancellationToken: TestContext.Current.CancellationToken);

        result.Population.Candidates.ShouldBe([10.0, 1.0, 2.0]);
    }

    [Fact]
    public void TheInterceptorSeesThePressureLimitBeforeItEndsTheRun()
    {
        var algorithm = Algorithm([10, 20], [30]) with { MaximumSelectionPressure = 1, MaximumGenerations = 4, Interceptor = new IgnorePressureLimit() };

        Run(algorithm).Select(state => state.Generation).ShouldBe([0, 1, 2, 3]);
        Run(algorithm with { Interceptor = null }).Select(state => state.Generation).ShouldBe([0, 1]);
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(double.NegativeInfinity, 5)]
    [InlineData(double.NaN, 5)]
    [InlineData(2, 4)]
    [InlineData(double.PositiveInfinity, 4)]
    public void MutationRateUsesTheSameThresholdSemanticsAsOtherEvolutionaryAlgorithms(double rate, double expected)
    {
        var algorithm = Algorithm([10, 20], [5]) with
        {
            MutationRate = rate,
            Mutator = new OffsetMutator(-1)
        };
        Run(algorithm)[^1].Population.Candidates.ShouldBe([expected, expected]);
    }

    [Fact]
    public void EvaluationCountValidationUsesTheSharedCandidatePairing()
    {
        var algorithm = Algorithm([10, 20], [5]) with { Evaluator = new EmptyEvaluator() };
        Should.Throw<ArgumentException>(() => Run(algorithm)).Message.ShouldContain("objective vectors");
    }

    [Fact]
    public void ZeroGenerationsDoesNotCreateAPopulation()
    {
        Run(Algorithm([10, 20], [5]) with { MaximumGenerations = 0 }).ShouldBeEmpty();
    }

    [Fact]
    public void SingleMemberPopulationWorksWithoutElites()
    {
        var result = Run(Algorithm([10], [5]) with { OffspringBatchSize = 1 })[^1];
        result.Population.Candidates.ShouldBe([5.0]);
    }

    [Fact]
    public void InterpolationDoesNotOverflowForOppositeExtremeParents()
    {
        var result = Run(Algorithm([-double.MaxValue, double.MaxValue], [-1]) with
        {
            ComparisonFactor = 0.5,
            MaximumSelectionPressure = 1
        })[^1];
        result.SuccessfulOffspring.ShouldBe(2);
    }

    private const int MixedMutationSeed = 7;

    private static OffspringSelectionGeneticAlgorithm<double> Algorithm(double[] population, double[] offspring)
    {
        return OffspringSelectionGeneticAlgorithm.Create(new ValuesCreator([.. population]), new ScriptedCrossover([.. offspring]), new OffsetMutator(0),
            selector: new CyclicSelector(), populationSize: population.Length, elites: 0, maximumGenerations: 2,
            mutationRate: 0, offspringBatchSize: 2, maximumSelectionPressure: 10);
    }

    private static List<OffspringSelectionState<double>> Run(OffspringSelectionGeneticAlgorithm<double> algorithm, ObjectiveDirection direction = ObjectiveDirection.Minimize)
    {
        return algorithm.RunStreaming(new ScalarProblem(direction), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();
    }

    private sealed class ScalarSpace : ISearchSpace<double>
    {
        public bool Contains(double candidate) => true;
    }

    private sealed class ScalarProblem(ObjectiveDirection direction = ObjectiveDirection.Minimize)
        : Problem<ScalarProblem, double, ScalarSpace>(SingleObjective.Create(direction), new ScalarSpace())
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<double> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return candidates.Select(x => new ObjectiveVector(x)).ToArray();
        }
    }

    // Unlike the problem evaluator, it never reads the run's token.
    private sealed record TokenIgnoringEvaluator : StatelessEvaluator<double>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<double> candidates, IRandomNumberGenerator random) =>
            candidates.Select(x => new ObjectiveVector(x)).ToArray();
    }

    private sealed record EmptyEvaluator : StatelessEvaluator<double>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<double> candidates, IRandomNumberGenerator random) => [];
    }

    private sealed record ConstantEvaluator : SingleCandidateEvaluator<double>
    {
        public override ObjectiveVector EvaluateCandidate(double candidate, IRandomNumberGenerator random) => 10;
    }

    private sealed record IgnorePressureLimit : StatelessInterceptor<double, OffspringSelectionState<double>>
    {
        public override OffspringSelectionState<double> Transform(OffspringSelectionState<double> currentState, OffspringSelectionState<double>? previousState, IRandomNumberGenerator random)
        {
            return currentState with { SelectionPressureLimitReached = false };
        }
    }

    private sealed record OneGenerationTerminator : StatelessTerminator<double, OffspringSelectionState<double>>
    {
        public override bool IsTerminalState(OffspringSelectionState<double> state, IRandomNumberGenerator random) => state.Generation >= 1;
    }

    private sealed record ValuesCreator(ValueArray<double> Values) : StatelessCreator<double>
    {
        public override IReadOnlyList<double> Create(int count, IRandomNumberGenerator random) => Values;
    }

    private sealed record CyclicSelector : StatelessSelector<double>
    {
        public override IReadOnlyList<EvaluatedCandidate<double>> Select(IReadOnlyList<EvaluatedCandidate<double>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random)
        {
            return Enumerable.Range(0, count).Select(i => population[i % population.Count]).ToArray();
        }
    }

    private sealed record ScriptedCrossover(ValueArray<double> Values) : Crossover<double>
    {
        protected override ICrossoverExecutor<double> CreateExecutor<TSearchState>(
            ResolutionScope<double, ISearchSpace<double>, IProblem<double, ISearchSpace<double>>, TSearchState> scope)
        {
            return new Executor(Values);
        }

        private sealed class Executor(ValueArray<double> values) : CrossoverExecutor<double>
        {
            private int position;

            public override IReadOnlyList<double> Cross(IReadOnlyList<Parents<double>> parents, IRandomNumberGenerator random)
            {
                return parents.Select(_ => values[position++ % values.Count]).ToArray();
            }
        }
    }

    private sealed record OffsetMutator(double Offset) : SingleCandidateMutator<double>
    {
        public override double MutateCandidate(double parent, IRandomNumberGenerator random) => parent + Offset;
    }

    private sealed record MissingMutator : StatelessMutator<double>
    {
        public override IReadOnlyList<double> Mutate(IReadOnlyList<double> parents, IRandomNumberGenerator random) => [];
    }

    private sealed record OffspringRefiner : StatelessRefiner<double>
    {
        // Fifteen is an exact scripted marker, not an approximate numerical result.
#pragma warning disable S1244
        public override IReadOnlyList<double> Refine(IReadOnlyList<double> candidates, IRandomNumberGenerator random)
        {
            return candidates.Select(x => x.Equals(15.0) ? 5.0 : x).ToArray();
        }
#pragma warning restore S1244
    }

    private sealed record RandomizedEvaluator : SingleCandidateEvaluator<double>
    {
        public override ObjectiveVector EvaluateCandidate(double candidate, IRandomNumberGenerator random) => candidate + random.NextDouble();
    }
}
