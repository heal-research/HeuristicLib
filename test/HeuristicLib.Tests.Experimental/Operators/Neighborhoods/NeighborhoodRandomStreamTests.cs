using HEAL.HeuristicLib.APIs.RoarNet;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Neighborhoods;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Neighborhoods;

public sealed class NeighborhoodRandomStreamTests
{
    [Fact]
    public void MoveEvaluation_AppliesAndEvaluatesWithSeparateStreams()
    {
        var recorder = new StreamRecorder();
        var problem = new RecordingProblem(recorder);

        new RecordingNeighborhood(recorder).Evaluate(1, 0, RandomNumberGenerator.Create(42), problem.SearchSpace, problem);

        recorder.ShouldHaveSeparateStreams(expectedCalls: 2);
    }

    [Fact]
    public void RoarNetProblem_ReturnsAnotherRandomSolutionForEveryRequest()
    {
        var problem = new RecordingProblem(new StreamRecorder());
        var neighborhood = new MutationNeighborhood<int, UnrestrictedSearchSpace<int>, RecordingProblem>(new UnchangedMutator());
        var roarNet = new RoarNetProblem<int, UnrestrictedSearchSpace<int>, RecordingProblem, int, int, int>(problem,
            new ProblemEvaluator<int>(), new ProblemEvaluator<int>(), neighborhood, neighborhood, neighborhood,
            new RandomCreator(), new RandomCreator(), new RandomCreator(), RandomNumberGenerator.Create(42), ResolutionScope.Create());

        var solutions = Enumerable.Range(0, 10).Select(_ => roarNet.RandomSolution().Genotype).ToArray();

        solutions.ShouldBeUnique();
    }

    private sealed record RecordingNeighborhood(StreamRecorder Recorder) : Neighborhood<int, UnrestrictedSearchSpace<int>, RecordingProblem, int>
    {
        public override IEnumerable<int> Moves(int candidate, IRandomNumberGenerator random, UnrestrictedSearchSpace<int> searchSpace, RecordingProblem problem) => [0];

        public override int Apply(int candidate, int move, IRandomNumberGenerator random, UnrestrictedSearchSpace<int> searchSpace, RecordingProblem problem)
        {
            Recorder.Record(random);
            return candidate;
        }
    }

    private sealed class RecordingProblem(StreamRecorder recorder)
        : Problem<RecordingProblem, int, UnrestrictedSearchSpace<int>>(SingleObjective.Minimize, UnrestrictedSearchSpace<int>.Instance)
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random)
        {
            recorder.Record(random);
            return [.. candidates.Select(candidate => new ObjectiveVector(candidate))];
        }
    }

    private sealed record UnchangedMutator : StatelessMutator<int, UnrestrictedSearchSpace<int>, RecordingProblem>
    {
        public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random, UnrestrictedSearchSpace<int> searchSpace, RecordingProblem problem) => parents;
    }

    // A single-candidate creator draws only from forks of the generator it receives.
    private sealed record RandomCreator : SingleCandidateCreator<int>
    {
        public override int CreateCandidate(IRandomNumberGenerator random) => random.NextInt(int.MaxValue);
    }
}
