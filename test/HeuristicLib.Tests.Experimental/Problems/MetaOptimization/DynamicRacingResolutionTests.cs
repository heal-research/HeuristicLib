using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using MetaCandidate = HEAL.HeuristicLib.CompositeCandidates.CompositeCandidate<HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.IntegerVectors.IntegerVector>;
using MetaSpace = HEAL.HeuristicLib.CompositeCandidates.CompositeSearchSpace<HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.IntegerVectors.IntegerVector, HEAL.HeuristicLib.IntegerVectors.IntegerVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.MetaOptimization;

public sealed class DynamicRacingResolutionTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, 3)]
    [InlineData(1, 1)]
    [InlineData(1, 3)]
    public async Task EpochChangeDuringMove_EndsTheStepAndEachStepCapturesAFreshBaseline(int burnInEpochs, int epochJump)
    {
        using var problem = new EpochProblem(epochLength: 10_000);
        problem.UpdateOnce();
        var moves = 0;
        var started = 0;
        var disposed = 0;
        var contender = new LifetimeProbeAlgorithm
        {
            BeforeMove = () =>
            {
                if (++moves % 2 != 0)
                    return;
                for (var update = 0; update < epochJump; update++)
                    problem.UpdateOnce();
            },
            Started = () => started++,
            Disposed = () => disposed++
        };
        var racing = new DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
            new MetaCreator(), new MetaMutator(), new BestPopulationStateMerger<int>(),
            _ => contender, algorithm => algorithm.Evaluator)
        {
            NoRacers = 2,
            BurnInEpochs = burnInEpochs,
            EarlyTerminationStrength = 0,
            HallOfFameStrength = 0
        };
        await using var stream = Run(ResolutionScope.Create(TestContext.Current.CancellationToken), racing, problem).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        (await stream.MoveNextAsync()).ShouldBeTrue();
        moves.ShouldBe(2);
        problem.CurrentEpoch.ShouldBe(1 + epochJump);
        started.ShouldBe(burnInEpochs == 0 ? 2 : 1);
        disposed.ShouldBe(started);

        // A change while the outer stream is paused precedes the next step's baseline.
        problem.UpdateOnce();
        (await stream.MoveNextAsync()).ShouldBeTrue();
        moves.ShouldBe(4);
        problem.CurrentEpoch.ShouldBe(2 + 2 * epochJump);
        started.ShouldBe(burnInEpochs == 0 ? 4 : 3);
        disposed.ShouldBe(started);
    }

    // Every contender resolves its algorithm in a child scope of its own, so contenders racing one algorithm reference get
    // separate executors.
    [Fact]
    public async Task ContendersOfOneAlgorithm_EachBuildTheirOwnExecutor()
    {
        using var problem = new EpochProblem(epochLength: 10_000);
        problem.UpdateOnce();
        var moves = 0;
        var built = 0;
        var started = 0;
        var contender = new LifetimeProbeAlgorithm
        {
            // An epoch change on every second move ends each race step.
            BeforeMove = () =>
            {
                if (++moves % 2 == 0)
                    problem.UpdateOnce();
            },
            Built = () => built++,
            Started = () => started++,
            Disposed = static () => { }
        };
        var racing = new DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
            new MetaCreator(), new MetaMutator(), new BestPopulationStateMerger<int>(),
            _ => contender, algorithm => algorithm.Evaluator)
        {
            NoRacers = 2,
            BurnInEpochs = 0,
            EarlyTerminationStrength = 0,
            HallOfFameStrength = 0
        };
        await using var stream = Run(ResolutionScope.Create(TestContext.Current.CancellationToken), racing, problem).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        (await stream.MoveNextAsync()).ShouldBeTrue();

        started.ShouldBe(2);
        built.ShouldBe(2);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task NewExecutorStartsIndependentBurnInWhilePausedExecutorKeepsProgress(int racers)
    {
        using var problem = new EpochProblem();
        var metaCreator = new MetaCreator();
        var metaMutator = new MetaMutator();
        var contender = new GeneticAlgorithm<int>
        {
            Creator = new CandidateCreator(),
            Crossover = SelectFirstParentCrossover<int>.Instance,
            Mutator = new CandidateMutator(),
            PopulationSize = 1,
            MaximumGenerations = 1
        };
        var sources = new List<GeneticAlgorithm<int>?>();
        var interceptor = new NoChangeOperator<Interception<PopulationState<int>>, int>();
        var racing = new DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, GeneticAlgorithm<int>>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
            metaCreator, metaMutator, new BestPopulationStateMerger<int>(),
            (_, source) => { sources.Add(source); return contender; }, algorithm => algorithm.Evaluator)
        {
            NoRacers = racers,
            BurnInEpochs = 1,
            EarlyTerminationStrength = 0,
            HallOfFameStrength = 0,
            Interceptor = interceptor
        };
        var creations = new CountAccumulator();
        var mutations = new CountAccumulator();
        var creatorObservation = metaCreator.Invocations.Observing(_ => creations.IncrementBy(1));
        var mutatorObservation = metaMutator.Invocations.Observing(_ => mutations.IncrementBy(1));
        var parent = ResolutionScope.Create(TestContext.Current.CancellationToken);
        // Prebind the contender so its internal evaluator must be rebound for each performance observer.
        _ = parent.Resolve<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>>(contender, problem);
        await using var paused = Run(parent, racing.Substitute(creatorObservation, mutatorObservation), problem).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await paused.MoveNextAsync()).ShouldBeTrue();
        creations.CurrentCount.ShouldBe(1);
        mutations.CurrentCount.ShouldBe(0);
        sources[0].ShouldBeNull();

        var evaluations = new CountAccumulator();
        var interceptions = new CountAccumulator();
        // A substitution does not reach what the builder creates, so the builder observes the contenders' evaluator.
        var observedContender = contender.Substitute(contender.Evaluator.Invocations.Observing(_ => evaluations.IncrementBy(1)));
        var observedRacing = (racing with { AlgBuilder = (_, source) => { sources.Add(source); return observedContender; } })
            .Substitute(creatorObservation, mutatorObservation, interceptor.Invocations.Observing(_ => interceptions.IncrementBy(1)));
        var child = parent.CreateChildScope();
        await using var observed = Run(child, observedRacing, problem).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await observed.MoveNextAsync()).ShouldBeTrue();
        sources[1].ShouldBeNull();
        creations.CurrentCount.ShouldBe(2);
        mutations.CurrentCount.ShouldBe(0);
        evaluations.CurrentCount.ShouldBeGreaterThan(0);
        interceptions.CurrentCount.ShouldBe(1);
        var observedEvaluations = evaluations.CurrentCount;

        (await paused.MoveNextAsync()).ShouldBeTrue();
        creations.CurrentCount.ShouldBe(2);
        mutations.CurrentCount.ShouldBe(racers - 1);
        evaluations.CurrentCount.ShouldBe(observedEvaluations);
        interceptions.CurrentCount.ShouldBe(1);

        var independentSourceIndex = sources.Count;
        var independent = ResolutionScope.Create(TestContext.Current.CancellationToken);
        await using var fresh = Run(independent, racing.Substitute(creatorObservation), problem).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await fresh.MoveNextAsync()).ShouldBeTrue();
        creations.CurrentCount.ShouldBe(3);
        sources[independentSourceIndex].ShouldBeNull();
        mutations.CurrentCount.ShouldBe(racers - 1);
    }

    // A substitution stops at the delegate, so an outer one reports it, and whoever writes the delegate places the
    // trace inside it, where every contender then records into the run's one trace.
    [Fact]
    public async Task ATraceOfContenders_IsPlacedInTheBuilder()
    {
        var contender = new LifetimeProbeAlgorithm { Started = static () => { }, Disposed = static () => { } };
        var trace = contender.Evaluator.Invocations.Trace(_ => 1);

        var outer = Racing(_ => contender);
        Should.Throw<InvalidOperationException>(() => outer.Substitute(trace.Expand())).Message.ShouldContain("AlgBuilder");

        using var innerProblem = new EpochProblem(epochLength: 10_000);
        innerProblem.UpdateOnce();
        var placed = ResolutionScope.Create(TestContext.Current.CancellationToken);
        await Steps(placed, Racing(_ => contender.Substitute(trace.Expand())), innerProblem);

        placed.Results.Result(trace).SampleCount.ShouldBeGreaterThan(0);

        static DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm> Racing(
            Func<MetaCandidate, LifetimeProbeAlgorithm> build) =>
            new(new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
                new MetaCreator(), new MetaMutator(), new BestPopulationStateMerger<int>(),
                (genotype, _) => build(genotype), algorithm => algorithm.Evaluator)
            {
                NoRacers = 2,
                BurnInEpochs = 0,
                EarlyTerminationStrength = 0,
                HallOfFameStrength = 0
            };

        static async Task Steps(ResolutionScope scope, IAlgorithm<int> racing, EpochProblem problem)
        {
            await using var stream = Run(scope, racing, problem).GetAsyncEnumerator(TestContext.Current.CancellationToken);
            for (var step = 0; step < 3; step++)
                (await stream.MoveNextAsync()).ShouldBeTrue();
        }
    }

    // An entry resolves the graph it built once at every restart, so its tracker spans the restarts: the incumbent's best
    // evaluation comes before its restarts, and only a tracker that kept it lets the incumbent win.
    [Fact]
    public async Task AContendersTracker_SpansItsRestarts()
    {
        using var problem = new EpochProblem(epochLength: 10_000);
        var moves = 0;
        var incumbentEvaluations = 0;
        var incumbentStarts = 0;
        // Each race ends after six moves, which alternate between the two contenders.
        Action beforeMove = () =>
        {
            if (++moves % 6 == 0)
                problem.UpdateOnce();
        };
        var incumbent = new LifetimeProbeAlgorithm
        {
            Steps = 1,
            Candidate = () => incumbentEvaluations++ == 0 ? 0 : 10,
            BeforeMove = beforeMove,
            Started = () => incumbentStarts++,
            Disposed = static () => { }
        };
        var challenger = new LifetimeProbeAlgorithm { Candidate = static () => 5, BeforeMove = beforeMove, Started = static () => { }, Disposed = static () => { } };
        var sources = new List<LifetimeProbeAlgorithm?>();
        var racing = new DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
            new MetaCreator(), new MetaMutator(), new BestPopulationStateMerger<int>(),
            (_, source) =>
            {
                sources.Add(source);
                return sources.Count == 1 ? incumbent : challenger;
            }, algorithm => algorithm.Evaluator)
        {
            NoRacers = 2,
            BurnInEpochs = 0,
            EarlyTerminationStrength = 0,
            HallOfFameStrength = 0
        };
        await using var stream = Run(ResolutionScope.Create(TestContext.Current.CancellationToken), racing, problem).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        (await stream.MoveNextAsync()).ShouldBeTrue();
        (await stream.MoveNextAsync()).ShouldBeTrue();

        incumbentStarts.ShouldBe(3);
        sources[2].ShouldBeSameAs(incumbent);
    }

    // Every challenger beats the incumbent, so two winners are known before the third race picks its challenger.
    // rate: never for NaN or rate <= 0; Bernoulli(rate) for 0 < rate < 1; always for rate >= 1
    [Theory]
    [InlineData(double.NaN, 3)]
    [InlineData(0.0, 3)]
    [InlineData(1.0, 2)]
    public async Task HallOfFameStrength_IsAThresholdRate(double strength, int expectedMutations)
    {
        var mutator = await RunThreeRacesWithTwoKnownWinners(strength);

        mutator.Mutations.ShouldBe(expectedMutations);
    }

    // A challenger is picked and mutated with one random stream, so a draw for the pick would shift the mutator's draws.
    [Fact]
    public async Task HallOfFameStrength_NaNTakesNoDrawLikeZero()
    {
        var withNaN = await RunThreeRacesWithTwoKnownWinners(double.NaN);
        var withZero = await RunThreeRacesWithTwoKnownWinners(0.0);

        withNaN.Draws.ShouldBe(withZero.Draws);
    }

    private static async Task<CountingUpMutator> RunThreeRacesWithTwoKnownWinners(double strength)
    {
        using var problem = new EpochProblem(epochLength: 2);
        var mutator = new CountingUpMutator();
        var racing = new DynamicRacingAlgorithm<
            int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [10])),
            new MetaCreator(), mutator, new BestPopulationStateMerger<int>(),
            (candidate, _) => new() { Candidate = () => -candidate.Part2[0], Started = static () => { }, Disposed = static () => { } },
            algorithm => algorithm.Evaluator)
        {
            NoRacers = 2,
            BurnInEpochs = 0,
            EarlyTerminationStrength = 0,
            HallOfFameStrength = strength
        };
        await using var stream = Run(ResolutionScope.Create(TestContext.Current.CancellationToken), racing, problem)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);

        for (var race = 0; race < 3; race++)
            (await stream.MoveNextAsync()).ShouldBeTrue();

        return mutator;
    }

    // Every contender evaluates one candidate per move, and a challenger's is worse than the incumbent's. The race starts
    // in epoch 1 and ends after both moved once, unless the strength disables early termination or a single contender has
    // nobody to beat. Then it runs until the epoch changes.
    [Theory]
    [InlineData(2, 0.1, 1)]
    [InlineData(2, 0.0, 2)]
    [InlineData(2, double.NaN, 2)]
    [InlineData(1, 0.1, 2)]
    [InlineData(0, 0.1, 2)]
    public async Task EarlyTermination_NeedsAPositiveStrengthAndTwoContenders(int racers, double strength, int expectedEpoch)
    {
        using var problem = new EpochProblem(epochLength: 4);
        problem.UpdateOnce();
        var racing = new DynamicRacingAlgorithm<
            int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
            new MetaCreator(), new CountingUpMutator(), new BestPopulationStateMerger<int>(),
            (candidate, _) => new() { Candidate = () => candidate.Part2[0], Started = static () => { }, Disposed = static () => { } },
            algorithm => algorithm.Evaluator)
        {
            NoRacers = racers,
            EarlyTerminationStrength = strength,
            HallOfFameStrength = 0,
            ModelObservationInterval = 1,
            MinimumModelObservationCount = 0
        };
        await using var stream = Run(ResolutionScope.Create(TestContext.Current.CancellationToken), racing, problem)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);

        (await stream.MoveNextAsync()).ShouldBeTrue();

        problem.CurrentEpoch.ShouldBe(expectedEpoch);
    }

    // A contender restarts after every move here, so each race evaluates in two runs of each of its three contenders.
    [Fact]
    public async Task ChallengersContendersAndRestarts_HaveSeparateRandomStreams()
    {
        using var problem = new EpochProblem(epochLength: 10_000);
        var recorder = new StreamRecorder();
        var moves = 0;
        var contender = new LifetimeProbeAlgorithm
        {
            Steps = 1,
            Evaluator = recorder.Record(new ProblemEvaluator<int>()),
            BeforeMove = () =>
            {
                if (++moves % 6 == 0)
                    problem.UpdateOnce();
            },
            Started = static () => { },
            Disposed = static () => { }
        };
        var racing = new DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
            recorder.Record(new MetaCreator()), recorder.Record(new MetaMutator()), new BestPopulationStateMerger<int>(),
            _ => contender, algorithm => algorithm.Evaluator)
        {
            NoRacers = 3,
            BurnInEpochs = 0,
            EarlyTerminationStrength = 0,
            HallOfFameStrength = 0
        };
        await using var stream = Run(ResolutionScope.Create(TestContext.Current.CancellationToken), racing, problem).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        (await stream.MoveNextAsync()).ShouldBeTrue();
        (await stream.MoveNextAsync()).ShouldBeTrue();

        // One creation, and in each of the two races two challengers and six evaluations.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 1 + (2 * (2 + 6)));
    }

    // Under an update policy that waits for iterations, only contenders that end their iterations on the problem let the
    // race's epoch end. Racing wraps its contenders itself, and a builder that wraps them too changes nothing.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Contenders_EndTheRacesEpochWhetherOrNotTheBuilderAppliesIterationUpdates(bool builderApplies)
    {
        using var problem = new EpochProblem(epochLength: 3, updatePolicy: UpdatePolicy.AfterEachIteration);
        var moves = 0;
        var contender = new LifetimeProbeAlgorithm
        {
            BeforeMove = () =>
            {
                if (++moves > 100)
                    throw new InvalidOperationException("The race did not end its epoch.");
            },
            Started = static () => { },
            Disposed = static () => { }
        };
        var racing = new DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, IAlgorithm<int, PopulationState<int>>>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
            new MetaCreator(), new MetaMutator(), new BestPopulationStateMerger<int>(),
            _ => builderApplies ? contender.ApplyingIterationUpdates() : contender, _ => contender.Evaluator)
        {
            NoRacers = 2,
            BurnInEpochs = 0,
            EarlyTerminationStrength = 0,
            HallOfFameStrength = 0
        };
        await using var stream = Run(ResolutionScope.Create(TestContext.Current.CancellationToken), racing, problem).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        (await stream.MoveNextAsync()).ShouldBeTrue();

        moves.ShouldBe(3);
        problem.CurrentEpoch.ShouldBe(1);
    }

    // The tracker is placed on a graph the entry keeps to itself, so a challenger is built from what the builder returned.
    [Fact]
    public async Task TheBuilder_ReceivesTheAlgorithmItReturnedWithoutTheTracker()
    {
        using var problem = new EpochProblem(epochLength: 10_000);
        var moves = 0;
        var contender = new LifetimeProbeAlgorithm
        {
            BeforeMove = () =>
            {
                if (++moves % 2 == 0)
                    problem.UpdateOnce();
            },
            Started = static () => { },
            Disposed = static () => { }
        };
        var sources = new List<LifetimeProbeAlgorithm?>();
        var racing = new DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
            new MetaCreator(), new MetaMutator(), new BestPopulationStateMerger<int>(),
            (_, source) =>
            {
                sources.Add(source);
                return contender;
            }, algorithm => algorithm.Evaluator)
        {
            NoRacers = 2,
            BurnInEpochs = 0,
            EarlyTerminationStrength = 0,
            HallOfFameStrength = 0
        };
        await using var stream = Run(ResolutionScope.Create(TestContext.Current.CancellationToken), racing, problem).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        (await stream.MoveNextAsync()).ShouldBeTrue();
        (await stream.MoveNextAsync()).ShouldBeTrue();

        sources.Count.ShouldBe(4);
        sources[0].ShouldBeNull();
        sources.Skip(1).ShouldAllBe(source => ReferenceEquals(source, contender));
        sources[1]!.Evaluator.ShouldBeOfType<ProblemEvaluator<int>>();
    }

    // Racers are compared by the problem's total order, with no lexicographic stand-in for an objective without one.
    [Fact]
    public void Racing_NeedsATotalOrderAndAPositiveObservationInterval()
    {
        using var singleObjective = new EpochProblem();
        using var multiObjective = new EpochProblem(MultiObjective.Minimize(2));
        var racing = new DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
            new MetaCreator(), new MetaMutator(), new BestPopulationStateMerger<int>(),
            _ => new LifetimeProbeAlgorithm { Started = static () => { }, Disposed = static () => { } }, algorithm => algorithm.Evaluator)
        {
            NoRacers = 2
        };

        racing.Validate(singleObjective).Diagnostics.ShouldBeEmpty();
        racing.Validate(multiObjective).Diagnostics.ShouldHaveSingleItem().Path.ShouldBeEmpty();
        // Advancing the next observation by zero would never pass the current evaluation.
        (racing with { ModelObservationInterval = 0 }).Validate(singleObjective)
            .Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("ModelObservationInterval");
        (racing with { ModelObservationInterval = 1 }).Validate(singleObjective).Diagnostics.ShouldBeEmpty();
    }

    private static IAsyncEnumerable<PopulationState<int>> Run(ResolutionScope scope, IAlgorithm<int> algorithm, EpochProblem problem) =>
        scope.Resolve<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>>(algorithm, problem)
            .RunStreamingAsync(RandomNumberGenerator.Create(1), ct: TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("step")]
    [InlineData("termination")]
    [InlineData("merge")]
    [InlineData("dispose")]
    [InlineData("merge-and-dispose")]
    public async Task FailedRace_DisposesEveryStartedContenderAndPreservesFailures(string phase)
    {
        var failure = new InvalidOperationException(phase);
        var objective = phase == "termination"
            ? new ObjectiveDirections([ObjectiveDirection.Minimize], Comparer<ObjectiveVector>.Create((_, _) => throw failure))
            : SingleObjective.Minimize;
        using var problem = new EpochProblem(objective);
        var started = 0;
        var disposed = 0;
        var evaluations = 0;
        var cleanupFailures = new List<Exception>();
        var contender = new LifetimeProbeAlgorithm
        {
            BeforeMove = () =>
            {
                if (phase == "step" && ++evaluations == 3)
                    throw failure;
            },
            Started = () => started++,
            Disposed = () =>
            {
                disposed++;
                if (phase is "dispose" or "merge-and-dispose")
                {
                    var cleanup = new InvalidOperationException($"cleanup {disposed}");
                    cleanupFailures.Add(cleanup);
                    throw cleanup;
                }
            }
        };
        var racing = new DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
            new MetaCreator(), new MetaMutator(),
            new DelegatingRacingStateMerger<int, PopulationState<int>>((states, _) => phase is "merge" or "merge-and-dispose" ? throw failure : states[0]),
            _ => contender, algorithm => algorithm.Evaluator)
        {
            NoRacers = 2,
            EarlyTerminationStrength = phase == "termination" ? 0.1 : 0,
            HallOfFameStrength = 0
        };
        await using var stream = Run(ResolutionScope.Create(TestContext.Current.CancellationToken), racing, problem).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        var exception = await Should.ThrowAsync<Exception>(async () => await stream.MoveNextAsync());

        started.ShouldBe(2);
        disposed.ShouldBe(2);
        if (phase is "dispose" or "merge-and-dispose")
        {
            var aggregate = exception.ShouldBeOfType<AggregateException>();
            aggregate.InnerExceptions.ShouldBe(phase == "merge-and-dispose" ? [failure, .. cleanupFailures] : cleanupFailures);
        }
        else
            exception.ShouldBeSameAs(failure);
    }

    // The meta creator runs over the meta search space, so the racing run's types say nothing about it.
    [Fact]
    public void MetaOperators_AreAskedAboutTheMetaSearchSpaceRatherThanTheRun()
    {
        using var problem = new EpochProblem(epochLength: 10_000);
        var execution = ExecutionSignature.For<UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>>();
        var valid = Racing(new CreatorForMetaSpace());
        var invalid = Racing(new CreatorForAnotherMetaSpace());

        execution.Supports(valid).ShouldBeTrue();
        execution.Supports(invalid).ShouldBeFalse();
        var diagnostic = SearchConfigurationValidation.Validate(invalid, problem, execution).Diagnostics.ShouldHaveSingleItem();
        diagnostic.Path.ShouldBe("Creator");
        diagnostic.Message.ShouldContain(nameof(CreatorForAnotherMetaSpace));

        static DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm> Racing(IOperator<Creation, MetaCandidate> creator) =>
            new(new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
                creator, new MetaMutator(), new BestPopulationStateMerger<int>(),
                _ => new LifetimeProbeAlgorithm { BeforeMove = static () => { }, Started = static () => { }, Disposed = static () => { } }, algorithm => algorithm.Evaluator)
            {
                NoRacers = 2
            };
    }

    // The racing algorithm holds the meta search space, so validation checks the meta operators' settings against it.
    [Fact]
    public void MetaOperators_AreCheckedAgainstTheMetaSearchSpaceBeforeTheRun()
    {
        using var problem = new EpochProblem(epochLength: 10_000);
        var metaSpace = new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1]));
        var creator = metaSpace.CombineCreators(new HEAL.HeuristicLib.RealVectors.UniformDistributedCreator { Minimum = [-1.0] }, new HEAL.HeuristicLib.IntegerVectors.UniformDistributedCreator());
        var racing = new DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, LifetimeProbeAlgorithm>(
            metaSpace, creator, new MetaMutator(), new BestPopulationStateMerger<int>(),
            _ => new LifetimeProbeAlgorithm { Started = static () => { }, Disposed = static () => { } }, algorithm => algorithm.Evaluator)
        {
            NoRacers = 2
        };

        racing.Validate(problem).Diagnostics.Select(diagnostic => diagnostic.Path).ShouldContain("Creator.Slots[0].Operator.Minimum");
    }

    // The evaluator uses the interceptor's scope, so preflight and resolution see the same run's search state.
    [Fact]
    public void ReevaluationInterceptor_AsksItsEvaluatorAboutTheExecutionItResolves()
    {
        using var problem = new EpochProblem(epochLength: 10_000);
        var execution = ExecutionSignature.For<UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>>();
        var valid = Interceptor(new EvaluatorUnder<PopulationState<int>>());
        var invalid = Interceptor(new EvaluatorUnder<ISearchState>());
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>>(problem);

        execution.Supports(valid).ShouldBeTrue();
        SearchConfigurationValidation.Validate(valid, problem, execution).IsValid.ShouldBeTrue();
        scope.Resolve(valid).ShouldNotBeNull();

        execution.Supports(invalid).ShouldBeFalse();
        var diagnostic = SearchConfigurationValidation.Validate(invalid, problem, execution).Diagnostics.ShouldHaveSingleItem();
        diagnostic.Path.ShouldBe("Evaluator");
        Should.Throw<InvalidOperationException>(() => scope.Resolve(invalid)).Message.ShouldContain("EvaluatorUnder");

        static ReevaluationInterceptor<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>> Interceptor(IOperator<Evaluation, int> evaluator) =>
            new(evaluator);
    }

    // Written for one search state, as a consumer's evaluator can be.
    private sealed record EvaluatorUnder<TRequired> : Operator<Evaluation, int>
        where TRequired : class, ISearchState
    {
        public override bool Supports(ExecutionSignature execution) => execution.SearchState == typeof(TRequired);

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope) =>
            scope.Resolve(new ProblemEvaluator<int>());
    }

    private sealed class AnotherMetaSpace : ISearchSpace<MetaCandidate>
    {
        public bool Contains(MetaCandidate candidate) => true;
    }

    private sealed record CreatorForMetaSpace : StatelessCreator<MetaCandidate, MetaSpace>
    {
        public override IReadOnlyList<MetaCandidate> Create(int count, IRandomNumberGenerator random, MetaSpace searchSpace) => new MetaCandidate[count];
    }

    private sealed record CreatorForAnotherMetaSpace : StatelessCreator<MetaCandidate, AnotherMetaSpace>
    {
        public override IReadOnlyList<MetaCandidate> Create(int count, IRandomNumberGenerator random, AnotherMetaSpace searchSpace) => new MetaCandidate[count];
    }

    private sealed record LifetimeProbeAlgorithm : Algorithm<LifetimeProbeAlgorithm, int, PopulationState<int>>
    {
        public IOperator<Evaluation, int> Evaluator { get; init; } = new ProblemEvaluator<int>();

        public static Parameter<LifetimeProbeAlgorithm, IOperator<Evaluation, int>> EvaluatorParameter { get; } =
            new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

        public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), EvaluatorParameter];

        public Action BeforeMove { get; init; } = static () => { };
        public Action Built { get; init; } = static () => { };
        public int Steps { get; init; } = 10;
        public Func<int> Candidate { get; init; } = static () => 0;
        public required Action Started { get; init; }
        public required Action Disposed { get; init; }

        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope)
        {
            Built();
            return new Executor(scope.Resolve(Evaluator), Steps, Candidate, BeforeMove, Started, Disposed);
        }

        private sealed class Executor(IEvaluationExecutor<int> evaluator, int steps, Func<int> candidate,
            Action beforeMove, Action started, Action disposed)
            : AlgorithmExecutor<PopulationState<int>>
        {
            public override async IAsyncEnumerable<PopulationState<int>> RunStreamingAsync(IRandomNumberGenerator random, PopulationState<int>? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
            {
                started();
                try
                {
                    for (var step = 0; step < steps; step++)
                    {
                        ct.ThrowIfCancellationRequested();
                        beforeMove();
                        int[] candidates = [candidate()];
                        var qualities = evaluator.Evaluate(candidates, random);
                        yield return Population.From(candidates.ToEvaluated(qualities)).ToPopulationState();
                        await Task.CompletedTask;
                    }
                }
                finally
                {
                    disposed();
                }
            }
        }
    }

    private sealed class EpochProblem(ObjectiveDirections? objective = null, int epochLength = 3, UpdatePolicy updatePolicy = UpdatePolicy.AfterEachBatchEvaluation)
        : DynamicProblem<EpochProblem, int, UnrestrictedSearchSpace<int>>(
            objective ?? SingleObjective.Minimize, UnrestrictedSearchSpace<int>.Instance, RandomNumberGenerator.Create(0),
            new EvaluationCountSchedule(epochLength), updatePolicy)
    {
        protected override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random, int epoch) => new(candidate);
        protected override void Update() { }
    }

    private sealed record MetaCreator : StatelessCreator<MetaCandidate>
    {
        public override IReadOnlyList<MetaCandidate> Create(int count, IRandomNumberGenerator random) =>
            Enumerable.Range(0, count).Select(_ => new MetaCandidate([0.0], [0])).ToArray();
    }

    // Draws from the stream it is given, unlike a per-candidate mutator, whose forked streams ignore earlier draws.
    private sealed record CountingUpMutator : StatelessMutator<MetaCandidate>
    {
        public int Mutations { get; private set; }
        public List<double> Draws { get; } = [];

        public override IReadOnlyList<MetaCandidate> Mutate(IReadOnlyList<MetaCandidate> parents, IRandomNumberGenerator random)
        {
            Draws.Add(random.NextDouble());
            return parents.Select(parent => new MetaCandidate(parent.Part1, [++Mutations])).ToArray();
        }
    }

    private sealed record MetaMutator : SingleCandidateMutator<MetaCandidate>
    {
        public override MetaCandidate MutateCandidate(MetaCandidate parent, IRandomNumberGenerator random) => parent;
    }

    private sealed record CandidateCreator : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random) => Enumerable.Repeat(0, count).ToArray();
    }

    private sealed record CandidateMutator : SingleCandidateMutator<int>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random) => parent;
    }
}
