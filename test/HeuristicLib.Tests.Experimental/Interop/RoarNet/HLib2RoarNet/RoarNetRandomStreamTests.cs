using HEAL.HeuristicLib.Interop.RoarNet;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Experimental.Interop.RoarNet.HLib2RoarNet;

public sealed class RoarNetRandomStreamTests
{
    private readonly StreamRecorder recorder = new();

    [Fact]
    public void EveryRandomSolution_IsCreatedWithItsOwnStream()
    {
        var roarNet = CreateRoarNetProblem();

        roarNet.RandomSolution();
        roarNet.RandomSolution();

        recorder.ShouldHaveSeparateStreams(expectedCalls: 2);
    }

    [Fact]
    public void EveryEvaluationRequest_GetsItsOwnStream()
    {
        var roarNet = CreateRoarNetProblem();

        roarNet.Objective(1);
        roarNet.Objective(1);
        roarNet.LowerBound(1);

        recorder.ShouldHaveSeparateStreams(expectedCalls: 3);
    }

    // The moves of one neighborhood differ between requests only when each request has its own stream.
    [Fact]
    public void EveryRequestForMoves_GetsItsOwnStream()
    {
        var roarNet = CreateRoarNetProblem();
        var solution = new RoarNetSolution<int>(1, roarNet);
        var neighborhood = roarNet.LocalNeighbourhood();

        _ = neighborhood.Moves(solution).ToArray();
        _ = neighborhood.RandomMove(solution);
        _ = neighborhood.RandomMove(solution);
        _ = neighborhood.RandomMoveWithOutReplacement(solution).ToArray();
        _ = roarNet.LocalNeighbourhood().RandomMove(solution);

        recorder.ShouldHaveSeparateStreams(expectedCalls: 5);
    }

    private RoarNetProblem<int, UnrestrictedSearchSpace<int>, RecordingProblem> CreateRoarNetProblem()
    {
        var moves = new RoarNetMoveOperators<int>(new RecordingNeighborhood(recorder), new RecordingMutator(recorder));
        return new(new RecordingProblem(recorder), new ProblemEvaluator<int>(), new ProblemEvaluator<int>(), moves, moves, moves,
            new RecordingCreator(recorder), new RecordingCreator(recorder), new RecordingCreator(recorder),
            RandomNumberGenerator.Create(42), ResolutionScope.Create());
    }

    private sealed record RecordingMutator(StreamRecorder Recorder) : StatelessMutator<int>
    {
        public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random)
        {
            Recorder.Record(random);
            return parents;
        }
    }

    private sealed record RecordingNeighborhood(StreamRecorder Recorder) : Neighborhood<int>, IExplorationExecutor<int>
    {
        protected override IExplorationExecutor<int> CreateExecutor<TRunSearchState>(
            ResolutionScope<int, ISearchSpace<int>, IProblem<int, ISearchSpace<int>>, TRunSearchState> scope)
        {
            return this;
        }

        public IEnumerable<Neighbors<int>> Explore(int current, int batchSize, IRandomNumberGenerator random)
        {
            Recorder.Record(random);
            return [Neighbors.FromBuilt(current, [current])];
        }
    }

    private sealed class RecordingProblem(StreamRecorder recorder)
        : Problem<RecordingProblem, int, UnrestrictedSearchSpace<int>>(SingleObjective.Minimize, UnrestrictedSearchSpace<int>.Instance)
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(
            IReadOnlyList<int> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            recorder.Record(random);
            return [.. candidates.Select(candidate => new ObjectiveVector(candidate))];
        }
    }

    private sealed record RecordingCreator(StreamRecorder Recorder) : SingleCandidateCreator<int>
    {
        public override int CreateCandidate(IRandomNumberGenerator random)
        {
            Recorder.Record(random);
            return 0;
        }
    }
}
