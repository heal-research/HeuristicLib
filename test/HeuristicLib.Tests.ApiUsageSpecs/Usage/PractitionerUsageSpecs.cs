using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.LocalSearch;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using NormalDistributedCreator = HEAL.HeuristicLib.RealVectors.NormalDistributedCreator;
using UniformDistributedCreator = HEAL.HeuristicLib.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Usage;

public class PractitionerUsageSpecs
{
    [Fact]
    public void StatelessOperators_CanBeInvokedDirectly_WithoutInstantiation()
    {
        var problem = CreateRastriginProblem(dimension: 3);
        var realSearchSpace = new BoundedRealVectorSearchSpace(3, [-1.0], [1.0]);
        var integerSearchSpace = new IntegerVectorSearchSpace(3, [-2], [2]);

        var randomIntegerVector = RandomNumberGenerator.Create(2025).NextIntegerVectorUniform([-2], [2], length: 4);
        randomIntegerVector.Count.ShouldBe(4);
        randomIntegerVector.All(x => x is >= -2 and <= 2).ShouldBeTrue();

        var randomIntegerVectorFromSearchSpace = RandomNumberGenerator.Create(2025).NextIntegerVectorUniform(integerSearchSpace);
        randomIntegerVectorFromSearchSpace.Count.ShouldBe(3);
        randomIntegerVectorFromSearchSpace.All(x => x is >= -2 and <= 2).ShouldBeTrue();

        var randomRealVector = RandomNumberGenerator.Create(2025).NextRealVectorUniform([-0.5], [0.5], length: 3);
        randomRealVector.Count.ShouldBe(3);
        randomRealVector.All(x => x is >= -0.5 and <= 0.5).ShouldBeTrue();

        var randomRealVectorFromSearchSpace = RandomNumberGenerator.Create(2025).NextRealVectorUniform(realSearchSpace);
        randomRealVectorFromSearchSpace.Count.ShouldBe(3);
        randomRealVectorFromSearchSpace.All(x => x is >= -1.0 and <= 1.0).ShouldBeTrue();

        RandomNumberGenerator.Create(2025).NextBools(3, probability: 0.0).ShouldBe([false, false, false]);
        RandomNumberGenerator.Create(2025).NextNormals(3, mu: 0.25, sigma: 0.0).ShouldBe([0.25, 0.25, 0.25]);
        var randomValues = new double[3];
        RandomNumberGenerator.Create(2025).NextDoubles(randomValues, low: -1, high: 1);
        randomValues.All(x => x is >= -1 and < 1).ShouldBeTrue();

        var roundedVector = new RealVector(1.6, -2.8, 0.2).RoundToIntegerVector(new IntegerVector(-2), new IntegerVector(2));
        roundedVector.ShouldBe(new IntegerVector(2, -2, 0));

        var floorVector = new RealVector(1.6, -2.8, 0.2).FloorToIntegerVector(new IntegerVector(-2), new IntegerVector(2));
        floorVector.ShouldBe(new IntegerVector(1, -2, 0));

        var ceilingVector = new RealVector(1.2, -1.8, 0.2).CeilToIntegerVector(integerSearchSpace.Minimum, integerSearchSpace.Maximum);
        ceilingVector.ShouldBe(new IntegerVector(2, -1, 1));

        var ceiledRealVector = new RealVector(1.2, -1.8, 0.2).Ceil();
        ceiledRealVector.ShouldBe(new RealVector(2.0, -1.0, 1.0));

        var permutation = RandomPermutationCreator.Create(RandomNumberGenerator.Create(2026), 5);
        permutation.Count.ShouldBe(5);
        permutation.Order().ToArray().ShouldBe([0, 1, 2, 3, 4]);

        var directPermutation = RandomNumberGenerator.Create(2026).NextPermutation(5);
        directPermutation.Order().ToArray().ShouldBe([0, 1, 2, 3, 4]);

        var directPermutationFromSearchSpace = RandomNumberGenerator.Create(2026).NextPermutation(new PermutationSearchSpace(5));
        directPermutationFromSearchSpace.Order().ToArray().ShouldBe([0, 1, 2, 3, 4]);

        var integerVector = HEAL.HeuristicLib.IntegerVectors.UniformDistributedCreator.Create(
          RandomNumberGenerator.Create(2027),
          length: 4,
          minimum: -2,
          maximum: 2);
        integerVector.Count.ShouldBe(4);
        integerVector.All(x => x is >= -2 and <= 2).ShouldBeTrue();

        var searchSpaceIntegerVector = HEAL.HeuristicLib.IntegerVectors.UniformDistributedCreator.Create(
          RandomNumberGenerator.Create(2027),
          integerSearchSpace);
        searchSpaceIntegerVector.Count.ShouldBe(3);
        searchSpaceIntegerVector.All(x => x is >= -2 and <= 2).ShouldBeTrue();

        var boundedRealVector = UniformDistributedCreator.Create(
          RandomNumberGenerator.Create(2027),
          length: 3,
          minimum: [-0.5],
          maximum: [0.5]);
        boundedRealVector.Count.ShouldBe(3);
        boundedRealVector.All(x => x is >= -0.5 and <= 0.5).ShouldBeTrue();

        var boundedRealVectorFromSearchSpace = UniformDistributedCreator.Create(
          RandomNumberGenerator.Create(2027),
          realSearchSpace,
          minimum: [-0.5],
          maximum: [0.5]);
        boundedRealVectorFromSearchSpace.Count.ShouldBe(3);
        boundedRealVectorFromSearchSpace.All(x => x is >= -0.5 and <= 0.5).ShouldBeTrue();

        var normalRealVector = NormalDistributedCreator.Create(
          RandomNumberGenerator.Create(2028),
          length: 3,
          minimum: [-1.0],
          maximum: [1.0],
          means: [0.25],
          sigmas: [0.0]);
        normalRealVector.ShouldBe(RealVector.Repeat(0.25, 3));

        var normalRealVectorFromSearchSpace = NormalDistributedCreator.Create(
          RandomNumberGenerator.Create(2028),
          realSearchSpace,
          means: [0.25],
          sigmas: [0.0]);
        normalRealVectorFromSearchSpace.ShouldBe(RealVector.Repeat(0.25, 3));

        var randomNormalRealVectorFromSearchSpace = RandomNumberGenerator.Create(2028).NextRealVectorNormal(
          realSearchSpace,
          means: [0.25],
          sigmas: [0.0]);
        randomNormalRealVectorFromSearchSpace.ShouldBe(RealVector.Repeat(0.25, 3));

        var normalIntegerVector = HEAL.HeuristicLib.IntegerVectors.NormalDistributedCreator.Create(
          RandomNumberGenerator.Create(2029),
          length: 3,
          minimum: integerSearchSpace.Minimum,
          maximum: integerSearchSpace.Maximum,
          means: [1.6],
          sigmas: [0.0]);
        normalIntegerVector.ShouldBe(new IntegerVector(2, 2, 2));

        var normalIntegerVectorFromSearchSpace = HEAL.HeuristicLib.IntegerVectors.NormalDistributedCreator.Create(
          RandomNumberGenerator.Create(2029),
          integerSearchSpace,
          means: [1.6],
          sigmas: [0.0]);
        normalIntegerVectorFromSearchSpace.ShouldBe(new IntegerVector(2, 2, 2));

        var randomNormalIntegerVectorFromSearchSpace = RandomNumberGenerator.Create(2029).NextIntegerVectorNormal(
          integerSearchSpace,
          means: [1.6],
          sigmas: [0.0]);
        randomNormalIntegerVectorFromSearchSpace.ShouldBe(new IntegerVector(2, 2, 2));

        RealVector parent = [1.0, 2.0, 3.0];
        RealVector otherParent = [9.0, 9.0, 9.0];

        NoChangeMutator.Mutate(parent, RandomNumberGenerator.Create(2030)).ShouldBe(parent);
        var gaussianChild = GaussianMutator.Mutate(parent, RandomNumberGenerator.Create(2031), realSearchSpace, positions: 1.0, mutationStrength: 100.0);
        realSearchSpace.Contains(gaussianChild).ShouldBeTrue();

        SelectFirstParentCrossover.Cross(Parents.From(parent, otherParent), RandomNumberGenerator.Create(2032)).ShouldBe(parent);
        SelectSecondParentCrossover.Cross(Parents.From(parent, otherParent), RandomNumberGenerator.Create(2032)).ShouldBe(otherParent);

        var edgeChild = EdgeRecombinationCrossover.Cross(
          [0, 1, 2, 3],
          [0, 2, 1, 3],
          RandomNumberGenerator.Create(2033));
        edgeChild.Order().ToArray().ShouldBe([0, 1, 2, 3]);

        var evaluations = problem.Evaluate([parent], RandomNumberGenerator.Create(2034), TestContext.Current.CancellationToken);
        evaluations.Count.ShouldBe(1);

        IReadOnlyList<EvaluatedCandidate<RealVector>> evaluatedCandidates =
        [
            EvaluatedCandidate.From(parent, new ObjectiveVector(2.0)),
            EvaluatedCandidate.From(otherParent, new ObjectiveVector(1.0))
        ];

        RandomSelector.Select(evaluatedCandidates, count: 2, RandomNumberGenerator.Create(2035)).Count.ShouldBe(2);
        ProportionalSelector.Select(evaluatedCandidates, problem.Objective, count: 2, RandomNumberGenerator.Create(2036), windowing: true).Count.ShouldBe(2);
        CommaSelectionReplacer.Replace(evaluatedCandidates, problem.Objective, count: 1).Single().ShouldBe(evaluatedCandidates[1]);

        IReadOnlyList<EvaluatedCandidate<RealVector>> offspring =
        [
            EvaluatedCandidate.From(RealVector.Create(5.0, 5.0, 5.0), new ObjectiveVector(0.5)),
            EvaluatedCandidate.From(RealVector.Create(7.0, 7.0, 7.0), new ObjectiveVector(3.0))
        ];
        var paretoReplacement = ParetoCrowdingReplacer.Replace(evaluatedCandidates, offspring, problem.Objective, count: 2, dominateOnEqualities: false);
        paretoReplacement.Select(solution => solution.ObjectiveVector[0]).Order().ToArray().ShouldBe([0.5, 1.0]);

        NeverTerminator.IsTerminalState().ShouldBeFalse();

        var state = SingleSolutionState.From(parent, evaluations[0]);
        IdentityInterceptor.Transform(state, previousState: null).ShouldBe(state);
    }

    [Fact]
    public async Task GeneticAlgorithm_BenchmarkExample_RunsToCompletion()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(problem.SearchSpace),
            new UniformArithmeticCrossover { Alpha = 0.7 },
            new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            selector: TournamentSelector.For(problem, tournamentSize: 2),
            populationSize: 24,
            maximumGenerations: 8,
            mutationRate: 0.2);

        var finalState = await algorithm.RunToCompletionAsync(
          problem,
          RandomNumberGenerator.Create(123),
          cancellationToken: TestContext.Current.CancellationToken);

        finalState.Population.EvaluatedCandidates.Count.ShouldBe(24);
        finalState.Population.EvaluatedCandidates.All(solution => problem.SearchSpace.Contains(solution.Candidate)).ShouldBeTrue();
    }

    [Fact]
    public void GeneticAlgorithm_InternalBudgetAndExternalEarlyStopping_AreDistinct()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var internallyCappedAlgorithm = CreateSimpleGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 2
        };
        var externallyCappedAlgorithm = CreateSimpleGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 5
        };

        var cannotExtendPastInternalCompletion = internallyCappedAlgorithm
            .TerminatedAfterIterations(5)
            .RunStreaming(
                problem, RandomNumberGenerator.Create(456), cancellationToken: TestContext.Current.CancellationToken)
            .ToList();
        var canStopEarlierThanInternalCompletion = externallyCappedAlgorithm
            .TerminatedAfterIterations(2)
            .RunStreaming(
                problem, RandomNumberGenerator.Create(456), cancellationToken: TestContext.Current.CancellationToken)
            .ToList();

        cannotExtendPastInternalCompletion.Count.ShouldBe(2);
        canStopEarlierThanInternalCompletion.Count.ShouldBe(2);
    }

    [Fact]
    public void GeneticAlgorithm_ExternalEarlyStopping_DoesNotInternallyCompleteAlgorithm()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var internalTerminator = new RecordingPopulationTerminator(5);
        var algorithm = CreateSimpleGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 5,
            Terminator = internalTerminator
        };

        var earlyStoppedStates = algorithm
            .TerminatedAfterIterations(2)
            .RunStreaming(
                problem, RandomNumberGenerator.Create(789), cancellationToken: TestContext.Current.CancellationToken)
            .ToList();

        earlyStoppedStates.Count.ShouldBe(2);
        internalTerminator.CheckedStateCount.ShouldBe(2);
        internalTerminator.HasTerminated.ShouldBeFalse();
    }

    [Fact]
    public void GeneticAlgorithm_MaxEvaluatorCalls_IsExternalBudgetOverObservedEvaluatorUsage()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var internalTerminator = new RecordingPopulationTerminator(5);
        var algorithm = CreateSimpleGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 5,
            Terminator = internalTerminator
        };

        var states = algorithm
            .LimitedToInvocations(algorithm.Evaluator, 2)
            .RunStreaming(
                problem,
                RandomNumberGenerator.Create(987),
                cancellationToken: TestContext.Current.CancellationToken)
              .ToList();

        states.Count.ShouldBe(2);
        states.All(state => state.Population.EvaluatedCandidates.Count == 16).ShouldBeTrue();
        internalTerminator.CheckedStateCount.ShouldBe(2);
        internalTerminator.HasTerminated.ShouldBeFalse();
    }

    [Fact]
    public void GeneticAlgorithm_EvaluatorCallAndEvaluatedGenotypeBudgets_CountDifferentUnits()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var algorithm = CreateSimpleGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 5
        };

        var statesByEvaluatorCalls = algorithm
            .LimitedToInvocations(algorithm.Evaluator, 2)
            .RunStreaming(
                problem,
                RandomNumberGenerator.Create(987),
                cancellationToken: TestContext.Current.CancellationToken)
              .ToList();
        var statesByEvaluatedCandidates = algorithm
            .LimitedToCandidates(algorithm.Evaluator, 2)
            .RunStreaming(
                problem,
                RandomNumberGenerator.Create(987),
                cancellationToken: TestContext.Current.CancellationToken)
              .ToList();

        statesByEvaluatorCalls.Count.ShouldBe(2);
        statesByEvaluatedCandidates.Count.ShouldBe(1);
        statesByEvaluatedCandidates.Single().Population.EvaluatedCandidates.Count.ShouldBe(16);
    }

    [Fact]
    public void GeneticAlgorithm_MaxEvaluatorDuration_IsExternalBudgetOverObservedEvaluatorWork()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var algorithm = CreateSimpleGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 5
        };

        var states = algorithm
            .LimitedToDuration(
                algorithm.Evaluator,
                TimeSpan.Zero)
            .RunStreaming(
                problem,
                RandomNumberGenerator.Create(987),
                cancellationToken: TestContext.Current.CancellationToken)
              .ToList();

        states.Count.ShouldBe(1);
        states.All(state => state.Population.EvaluatedCandidates.Count == 16).ShouldBeTrue();
    }

    [Fact]
    public void GeneticAlgorithm_MaxAlgorithmDuration_IsExternalBudgetOverActiveStateProductionWork()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var algorithm = CreateSimpleGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 5
        };

        var states = algorithm
            .LimitedToDuration(
                TimeSpan.Zero)
            .RunStreaming(
                problem,
                RandomNumberGenerator.Create(987),
                cancellationToken: TestContext.Current.CancellationToken)
              .ToList();

        states.Count.ShouldBe(1);
        states.All(state => state.Population.EvaluatedCandidates.Count == 16).ShouldBeTrue();
    }

    [Fact]
    public void GeneticAlgorithm_OperatorBudgets_CanCountMutatorCallsOrMutatedCandidates()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var algorithm = CreateSimpleGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 5,
            MutationRate = 1.0
        };

        var statesByMutatorCalls = algorithm
            .LimitedToInvocations(
                algorithm.Mutator,
                maximumInvocations: 1)
            .RunStreaming(
                problem,
                RandomNumberGenerator.Create(987),
                cancellationToken: TestContext.Current.CancellationToken)
              .ToList();
        var statesByMutatedCandidates = algorithm
            .LimitedToCandidates(
                algorithm.Mutator,
                maximumCandidates: 20)
            .RunStreaming(
                problem,
                RandomNumberGenerator.Create(987),
                cancellationToken: TestContext.Current.CancellationToken)
              .ToList();

        statesByMutatorCalls.Count.ShouldBe(2);
        statesByMutatorCalls.All(state => state.Population.EvaluatedCandidates.Count == 16).ShouldBeTrue();
        statesByMutatedCandidates.Count.ShouldBe(3);
        statesByMutatedCandidates.All(state => state.Population.EvaluatedCandidates.Count == 16).ShouldBeTrue();
    }

    [Fact]
    public void InspectionWrappers_CanBeConstructedDirectlyOrThroughAnalyzerSources()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var mutator = CreateSimpleGeneticAlgorithm(problem).Mutator;
        var counter = new Counter();

        var counted = mutator.Counted(counter, OperatorCountMetric.Candidates);
        var measurement = new Duration();

        counted.ChildOperator.ShouldBeSameAs(mutator);
        counted.Counter.ShouldBeSameAs(counter);
        counted.Metric.ShouldBe(OperatorCountMetric.Candidates);
        mutator.Substitute(mutator.Invocations.Timing(measurement)).ShouldBe(mutator.Timed(measurement));
    }

    [Fact]
    public void GeneticAlgorithm_OperatorDurationBudget_CanMeasureMutatorWork()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var algorithm = CreateSimpleGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 5,
            MutationRate = 1.0
        };

        var states = algorithm
            .LimitedToDuration(
                algorithm.Mutator,
                TimeSpan.Zero)
            .RunStreaming(
                problem,
                RandomNumberGenerator.Create(987),
                cancellationToken: TestContext.Current.CancellationToken)
              .ToList();

        states.Count.ShouldBe(1);
        states.All(state => state.Population.EvaluatedCandidates.Count == 16).ShouldBeTrue();
    }

    [Fact]
    public void GeneticAlgorithm_SharedOperatorCounter_CanDriveExternalEarlyStopping()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var baseAlgorithm = CreateSimpleGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 5,
            MutationRate = 1.0
        };
        // One counter counts the crossover where it is attached and the mutator where it is placed.
        var counter = new Counter();
        var observedAlgorithm = baseAlgorithm with { Mutator = baseAlgorithm.Mutator.Counted(counter) };
        var algorithm = observedAlgorithm.TerminatedBy(AfterOperatorCountTerminator.For(problem, counter, maximumCount: 2));

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(987), [baseAlgorithm.Crossover.Invocations.Counting(counter)], cancellationToken: TestContext.Current.CancellationToken);
        var states = run.Stream()
              .ToList();

        states.Count.ShouldBe(2);
        states.All(state => state.Population.EvaluatedCandidates.Count == 16).ShouldBeTrue();
        run.Result(counter).CurrentCount.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task RandomSearch_BaselineExample_UsesTheWholeEvaluationBudget()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var baseline = RandomSearch.Create(new UniformDistributedCreator(), maximumCandidates: 250);
        var evaluations = new Counter();
        var run = baseline.CreateRun(problem, RandomNumberGenerator.Create(321),
            [baseline.Evaluator.Invocations.CountingCandidates(evaluations)],
            cancellationToken: TestContext.Current.CancellationToken);

        var best = (await run.CompleteAsync()).EvaluatedCandidate;

        run.Result(evaluations).CurrentCount.ShouldBe(250);
        problem.SearchSpace.Contains(best.Candidate).ShouldBeTrue();
    }

    [Fact]
    public async Task HillClimber_BenchmarkExample_RunsToCompletion()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var algorithm = new HillClimber<RealVector>
        {
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Mutator = new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            Direction = LocalSearchDirection.FirstImprovement,
            BatchSize = 4,
            MaxNeighbors = 12
        }.TerminatedAfterIterations(10);

        var finalState = await algorithm.RunToCompletionAsync(
          problem,
          RandomNumberGenerator.Create(321),
          cancellationToken: TestContext.Current.CancellationToken);

        problem.SearchSpace.Contains(finalState.EvaluatedCandidate.Candidate).ShouldBeTrue();
    }

    [Fact]
    public void HillClimber_StructuralCompletion_DoesNotRequireExternalIterationCap()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var algorithm = new HillClimber<RealVector>
        {
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Mutator = NoChangeMutator.For(problem),
            Direction = LocalSearchDirection.FirstImprovement,
            BatchSize = 4,
            MaxNeighbors = 12
        };

        var states = algorithm.RunStreaming(
          problem,
          RandomNumberGenerator.Create(654),
          cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.Count.ShouldBe(1);
        problem.SearchSpace.Contains(states.Single().EvaluatedCandidate.Candidate).ShouldBeTrue();
    }

    [Fact]
    public async Task RepeatedExecution_Example_RunsEachRepetition()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var algorithm = new HillClimber<RealVector>
        {
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Mutator = new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            Direction = LocalSearchDirection.FirstImprovement,
            BatchSize = 4,
            MaxNeighbors = 12
        }.TerminatedAfterIterations(6);
        var repeated = algorithm.Repeat(3);

        var results = await repeated.RunToCompletionAsync(
          problem,
          RandomNumberGenerator.Create(999),
          cancellationToken: TestContext.Current.CancellationToken);

        results.Length.ShouldBe(3);
        results.Select(result => result.Trial.Repetition).ShouldBe([0, 1, 2]);
        results.All(result => problem.SearchSpace.Contains(result.State.EvaluatedCandidate.Candidate)).ShouldBeTrue();
    }

    [Fact]
    public async Task EvolutionStrategy_BenchmarkExample_RunsToCompletion()
    {
        var problem = CreateRastriginProblem(dimension: 4);
        var algorithm = new EvolutionStrategy<RealVector>
        {
            PopulationSize = 8,
            NumberOfOffspring = 8,
            Strategy = EvolutionStrategyType.Plus,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Mutator = new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            Crossover = null,
            Selector = TournamentSelector.For(problem, tournamentSize: 2),
            MaximumGenerations = 5
        };

        var finalState = await algorithm.RunToCompletionAsync(
          problem,
          RandomNumberGenerator.Create(555),
          cancellationToken: TestContext.Current.CancellationToken);

        finalState.Population.EvaluatedCandidates.Count.ShouldBe(8);
        finalState.Population.EvaluatedCandidates.All(solution => problem.SearchSpace.Contains(solution.Candidate)).ShouldBeTrue();
    }

    private static TestFunctionProblem CreateRastriginProblem(int dimension)
    {
        return new TestFunctionProblem(new RastriginFunction(dimension));
    }

    private static GeneticAlgorithm<RealVector> CreateSimpleGeneticAlgorithm(
      TestFunctionProblem problem)
    {
        return new GeneticAlgorithm<RealVector>
        {
            PopulationSize = 16,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Crossover = new UniformArithmeticCrossover { Alpha = 0.7 },
            Mutator = new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            Selector = TournamentSelector.For(problem, tournamentSize: 2),
            MutationRate = 0.2,
            Elites = 1
        };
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
