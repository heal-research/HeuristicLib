using System.Collections.Concurrent;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Algorithms.LocalSearch;

public class HillClimberTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void NoImprovementPublishesTheReevaluatedIncumbentOnceAndStops(int oldScore)
    {
        var evaluated = new ConcurrentQueue<int>();
        var initial = SingleSolutionState.From(0, new ObjectiveVector(oldScore));
        var algorithm = HillClimber.Create(new ConstantCreator(0), new OffsetMutator(1),
            maxNeighbors: 2, batchSize: 2, reevaluation: Trigger.EveryIteration());

        var states = algorithm.RunStreaming(RecordingProblem(evaluated), RandomNumberGenerator.Create(42), initial,
            TestContext.Current.CancellationToken).AsEnumerable().Take(2).ToList();

        var final = states.ShouldHaveSingleItem();
        final.EvaluatedCandidate.Candidate.ShouldBe(0);
        final.EvaluatedCandidate.ObjectiveVector[0].ShouldBe(0);
        initial.EvaluatedCandidate.ObjectiveVector[0].ShouldBe(oldScore);
        evaluated.ShouldBe([0, 1, 1]);
    }

    [Fact]
    public void ImprovementUsesTheRefreshedScoreAndContinuesSearching()
    {
        var initial = SingleSolutionState.From(2, new ObjectiveVector(0));
        var algorithm = CreateHillClimber(initialValue: 2, mutationOffset: -1) with { Reevaluation = Trigger.EveryIteration() };

        var states = algorithm.RunStreaming(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42),
            initial, TestContext.Current.CancellationToken).AsEnumerable().Take(2).ToList();

        states.Select(StateCandidate).ShouldBe([1, 0]);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void RunStreaming_AtALocalOptimum_YieldsOnlyANewlyCreatedState(bool supplyInitialState, int expectedStates)
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var algorithm = CreateHillClimber(initialValue: 0, mutationOffset: 1);
        var initialState = supplyInitialState ? SingleSolutionState.From(0, new ObjectiveVector(0.0)) : null;
        var states = algorithm.TerminatedAfterIterations(5)
            .RunStreaming(problem, RandomNumberGenerator.Create(42), initialState, TestContext.Current.CancellationToken)
            .ToList();

        states.Select(StateCandidate).ShouldBe(Enumerable.Repeat(0, expectedStates));
    }

    // Mutators fork the generator per candidate position without advancing it, so a batch that reused the step's
    // generator would repeat the first batch's neighbors.
    [Fact]
    public void RunStreaming_WithSeveralNeighborBatches_EvaluatesDifferentNeighborsInEachBatch()
    {
        var evaluated = new ConcurrentQueue<int>();
        var algorithm = new HillClimber<int>
        {
            Creator = new ConstantCreator(0),
            Mutator = new RandomStepMutator(Low: 1, High: 1_000_000),
            MaxNeighbors = 4,
            BatchSize = 2
        };

        // Every neighbor is worse, so the step examines all batches and the run ends at the initial state.
        algorithm.RunStreaming(RecordingProblem(evaluated), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();

        var neighbors = evaluated.Skip(1).ToArray();
        neighbors.Length.ShouldBe(4);
        neighbors.Distinct().Count().ShouldBe(4);
    }

    // maxNeighbors, with a batch size of two: none for maxNeighbors <= 0; a cut first batch for 1; one full batch for
    // 2; a full batch and a cut last batch for 3.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RunStreaming_WithoutAnImprovingNeighbor_EvaluatesMaxNeighborsNeighbors(int maxNeighbors)
    {
        var evaluated = new ConcurrentQueue<int>();
        var algorithm = new HillClimber<int>
        {
            Creator = new ConstantCreator(0),
            Mutator = new RandomStepMutator(Low: 1, High: 1_000_000),
            MaxNeighbors = maxNeighbors,
            BatchSize = 2
        };

        // Every neighbor is worse, so the step examines all batches and the run ends at the initial state.
        algorithm.RunStreaming(RecordingProblem(evaluated), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();

        evaluated.Count.ShouldBe(1 + maxNeighbors);
    }

    [Fact]
    public void RunStreaming_WithFirstImprovement_MovesToTheBestNeighborOfTheFirstImprovingBatch()
    {
        var evaluated = new ConcurrentQueue<int>();
        var algorithm = new HillClimber<int>
        {
            Creator = new ConstantCreator(0),
            Mutator = new PositionStepMutator(),
            Direction = LocalSearchDirection.FirstImprovement,
            MaxNeighbors = 8,
            BatchSize = 2
        };

        // The batch's neighbors are -1 and -2. Both improve, so the first neighbor improves but the second is the best.
        var states = algorithm.TerminatedAfterIterations(2)
            .RunStreaming(RecordingProblem(evaluated), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken)
            .ToList();

        evaluated.Count.ShouldBe(1 + 2, "The step stops after the first improving batch.");
        StateCandidate(states[1]).ShouldBe(-2);
    }

    [Fact]
    public void RunStreaming_WithBestImprovement_MovesToTheBestNeighborOfAllBatches()
    {
        var evaluated = new ConcurrentQueue<int>();
        var algorithm = new HillClimber<int>
        {
            Creator = new ConstantCreator(0),
            Mutator = new RandomStepMutator(Low: -1_000, High: 0),
            Direction = LocalSearchDirection.BestImprovement,
            MaxNeighbors = 8,
            BatchSize = 2
        };

        // Every neighbor improves on the initial candidate, so a later batch can improve on it without beating an
        // earlier batch.
        var states = algorithm.TerminatedAfterIterations(2)
            .RunStreaming(RecordingProblem(evaluated), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken)
            .ToList();

        states.Count.ShouldBe(2);
        StateCandidate(states[1]).ShouldBe(evaluated.Skip(1).Take(8).Min());
    }

    // The batch's neighbors are -1 to -4. The first trades one objective for the other, the next two dominate the initial
    // candidate but not each other, and the last dominates both. Every neighbor of -4 is a trade-off, so the search ends.
    [Fact]
    public void RunStreaming_WithoutATotalOrder_MovesOnlyToADominatingNeighbor()
    {
        var problem = new FuncProblem<int, DummySearchSpace<int>>(
            static candidate => candidate switch
            {
                0 => new ObjectiveVector(3.0, 3.0),
                -1 => new ObjectiveVector(1.0, 4.0),
                -2 => new ObjectiveVector(2.0, 3.0),
                -3 => new ObjectiveVector(3.0, 2.0),
                -4 => new ObjectiveVector(2.0, 2.0),
                _ => new ObjectiveVector(0.0, 5.0)
            },
            DummySearchSpace<int>.Instance,
            MultiObjective.Minimize(2));
        var algorithm = new HillClimber<int> { Creator = new ConstantCreator(0), Mutator = new PositionStepMutator(), MaxNeighbors = 4, BatchSize = 4 };

        var states = algorithm.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.Select(StateCandidate).ShouldBe([0, -4]);
    }

    // batchSize: acts as one for size <= 0, the nearest intended size.
    [Theory]
    [InlineData(0)]
    [InlineData(int.MinValue)]
    public void RunStreaming_WithBatchSizeBelowOne_ClimbsLikeBatchSizeOne(int batchSize)
    {
        var problem = ExecutorConstruction.RealVectorProblem(SingleObjective.Minimize);
        var climber = AlgorithmTrial.Climber(ExecutorConstruction.RealVectorSpace);

        var expected = Climb(climber with { BatchSize = 1 });

        expected.Length.ShouldBeGreaterThan(1, "The comparison needs at least one improving step.");
        Climb(climber with { BatchSize = batchSize }).ShouldBe(expected);

        RealVector[] Climb(HillClimber<RealVector> algorithm)
        {
            IEnumerable<SingleSolutionState<RealVector>> states = algorithm.TerminatedAfterIterations(4)
                .RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
            return states.Select(state => state.EvaluatedCandidate.Candidate).ToArray();
        }
    }

    private static HillClimber<int> CreateHillClimber(
        int initialValue,
        int mutationOffset)
    {
        return new HillClimber<int>
        {
            Creator = new ConstantCreator(initialValue),
            Mutator = new OffsetMutator(mutationOffset),
            Direction = LocalSearchDirection.FirstImprovement,
            MaxNeighbors = 4,
            BatchSize = 2
        };
    }

    private static IProblem<int, DummySearchSpace<int>> RecordingProblem(ConcurrentQueue<int> evaluated) =>
        FuncProblem.Create(
            evaluateFunc: (int candidate) =>
            {
                evaluated.Enqueue(candidate);
                return candidate;
            },
            encoding: DummySearchSpace<int>.Instance,
            objective: SingleObjective.Minimize);

    private static int StateCandidate(SingleSolutionState<int> state) => state.EvaluatedCandidate.Candidate;

    private sealed record ConstantCreator(int Value) : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(
            int count,
            IRandomNumberGenerator random) =>
            Enumerable.Repeat(Value, count).ToArray();
    }

    private sealed record OffsetMutator(int Offset) : StatelessMutator<int>
    {
        public override IReadOnlyList<int> Mutate(
            IReadOnlyList<int> parents,
            IRandomNumberGenerator random) =>
            parents.Select(parent => parent + Offset).ToArray();
    }

    // Steps the candidate at position i down by i + 1, so a batch's best neighbor is its last.
    private sealed record PositionStepMutator : StatelessMutator<int>
    {
        public override IReadOnlyList<int> Mutate(
            IReadOnlyList<int> parents,
            IRandomNumberGenerator random) =>
            parents.Select((parent, index) => parent - (index + 1)).ToArray();
    }

    private sealed record RandomStepMutator(int Low, int High) : SingleCandidateMutator<int>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random) => parent + random.NextInt(Low, High);
    }
}
