using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Core.Algorithms;

public class RandomSearchTests
{
    // maximumCandidates, with a batch size of three: no batch for maximumCandidates <= 0; one cut batch for 1 and 2; one
    // full batch for 3; a full batch and a cut last batch for 4 and 5; two full batches for 6.
    [Theory]
    [InlineData(int.MinValue, new int[0])]
    [InlineData(0, new int[0])]
    [InlineData(1, new[] { 1 })]
    [InlineData(2, new[] { 2 })]
    [InlineData(3, new[] { 3 })]
    [InlineData(4, new[] { 3, 1 })]
    [InlineData(5, new[] { 3, 2 })]
    [InlineData(6, new[] { 3, 3 })]
    public void RunStreaming_CutsTheLastBatchToTheCandidatesLeft(int maximumCandidates, int[] expectedBatches)
    {
        var creator = new ScriptedCreator(0);

        var states = Stream(RandomSearch.Create(creator, maximumCandidates: maximumCandidates, batchSize: 3), Minimize);

        creator.Batches.ShouldBe(expectedBatches);
        states.Count.ShouldBe(expectedBatches.Length);
    }

    [Fact]
    public void RunStreaming_WithoutALimit_CreatesFullBatchesUntilTheConsumerStops()
    {
        var creator = new ScriptedCreator(0);
        var algorithm = RandomSearch.Create(creator, maximumCandidates: null, batchSize: 3);

        Stream(algorithm.TerminatedAfterIterations(4), Minimize).Count.ShouldBe(4);

        creator.Batches.ShouldBe([3, 3, 3, 3]);
    }

    // batchSize: acts as one for size <= 0, the nearest intended size.
    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(0)]
    [InlineData(1)]
    public void RunStreaming_WithBatchSizeBelowOne_CreatesSingleCandidates(int batchSize)
    {
        var creator = new ScriptedCreator(0);

        Stream(RandomSearch.Create(creator, maximumCandidates: 2, batchSize: batchSize), Minimize);

        creator.Batches.ShouldBe([1, 1]);
    }

    // Candidates with the same tens digit are equally good. The batches cover a tie within a batch, a tie with the best
    // of an earlier batch, a worse batch and a batch whose last candidate is the best.
    [Fact]
    public void RunStreaming_YieldsTheFirstOfTheBestCandidatesSoFar()
    {
        var creator = new ScriptedCreator(31, 21, 22, 23, 24, 25, 40, 50, 60, 20, 15, 11, 30, 12, 5);

        var states = Stream(RandomSearch.Create(creator, maximumCandidates: 15, batchSize: 3), TensDigit(SingleObjective.Minimize));

        states.Select(StateCandidate).ShouldBe([21, 21, 21, 15, 5]);
    }

    [Fact]
    public void RunStreaming_WhenMaximizing_KeepsTheLargestObjective()
    {
        var creator = new ScriptedCreator(10, 21, 22, 5, 30, 31);

        var states = Stream(RandomSearch.Create(creator, maximumCandidates: 6, batchSize: 2), TensDigit(SingleObjective.Maximize));

        states.Select(StateCandidate).ShouldBe([21, 21, 30]);
    }

    // Candidate 1 trades one objective of candidate 0 for the other. Candidate 2 dominates 0, and candidate 3 dominates
    // 0 but not 2.
    [Fact]
    public void RunStreaming_WithoutATotalOrder_ReplacesTheCandidateOnlyByADominatingOne()
    {
        var problem = new FuncProblem<int, DummySearchSpace<int>>(
            static candidate => candidate switch
            {
                0 => new ObjectiveVector(3.0, 3.0),
                1 => new ObjectiveVector(1.0, 4.0),
                2 => new ObjectiveVector(2.0, 3.0),
                _ => new ObjectiveVector(3.0, 2.0)
            },
            DummySearchSpace<int>.Instance,
            MultiObjective.Minimize(2));

        var states = Stream(RandomSearch.Create(new ScriptedCreator(0, 1, 2, 3), maximumCandidates: 4, batchSize: 1), problem);

        states.Select(StateCandidate).ShouldBe([0, 0, 2, 2]);
    }

    [Fact]
    public void RunStreaming_FromAState_KeepsItsCandidateAndHasTheWholeLimitAgain()
    {
        var creator = new ScriptedCreator(7, 6, 3, 4);
        var initial = SingleSolutionState.From(5, new ObjectiveVector(5));

        var states = Stream(RandomSearch.Create(creator, maximumCandidates: 4, batchSize: 2), Minimize, initial);

        states.Select(StateCandidate).ShouldBe([5, 3]);
        creator.Batches.ShouldBe([2, 2]);
    }

    [Fact]
    public void Refiner_ImprovesTheCandidatesThatAreEvaluatedAndKept()
    {
        var algorithm = RandomSearch.Create(new ScriptedCreator(4, 2), refiner: new DecrementRefiner(), maximumCandidates: 2);

        var state = Stream(algorithm, Minimize).ShouldHaveSingleItem();

        state.EvaluatedCandidate.Candidate.ShouldBe(1);
        state.EvaluatedCandidate.ObjectiveVector[0].ShouldBe(1);
    }

    private static IProblem<int, DummySearchSpace<int>> Minimize { get; } =
        FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

    private static IProblem<int, DummySearchSpace<int>> TensDigit(ObjectiveDirections objective)
    {
        return FuncProblem.Create(static (int candidate) => Math.Floor(candidate / 10.0), DummySearchSpace<int>.Instance, objective);
    }

    private static IReadOnlyList<SingleSolutionState<int>> Stream(
        IAlgorithm<int, SingleSolutionState<int>> algorithm,
        IProblem<int, DummySearchSpace<int>> problem,
        SingleSolutionState<int>? initialState = null)
    {
        return algorithm.RunStreaming(problem, RandomNumberGenerator.Create(42), initialState, TestContext.Current.CancellationToken).ToList();
    }

    private static int StateCandidate(SingleSolutionState<int> state) => state.EvaluatedCandidate.Candidate;

    // Creates the listed candidates in order, starting over at the end, and records the size of each batch.
    private sealed record ScriptedCreator : StatelessCreator<int>
    {
        private readonly int[] candidates;
        private int created;

        public ScriptedCreator(params int[] candidates)
        {
            this.candidates = candidates;
        }

        public List<int> Batches { get; } = [];

        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random)
        {
            Batches.Add(count);
            return Enumerable.Range(0, count).Select(_ => candidates[created++ % candidates.Length]).ToArray();
        }
    }

    private sealed record DecrementRefiner : SingleCandidateRefiner<int>
    {
        public override int RefineCandidate(int candidate, IRandomNumberGenerator random) => candidate - 1;
    }
}
