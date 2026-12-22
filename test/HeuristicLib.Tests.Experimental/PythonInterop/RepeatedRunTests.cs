using System.Collections.Concurrent;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.PythonInterop;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.PythonInterop;

// A batch reads its data file once, so changing the file during the batch cannot mix two versions of the data. Repetitions
// over one problem receive the same search space object, which does not depend on when each of them starts.
public class RepeatedRunTests
{
    private const int Repetitions = 4;

    [Fact]
    public void RunTravelingSalesmanConfigurable_RunsEveryRepetitionOnOneProblem()
    {
        using var file = new TemporaryFile(".tsp", "NAME: test\nTYPE: TSP\nDIMENSION: 3\nEDGE_WEIGHT_TYPE: EUC_2D\nNODE_COORD_SECTION\n1 0 0\n2 3 4\n3 6 8\nEOF\n");
        var creator = new RecordingCreator<Permutation, PermutationSearchSpace>((random, searchSpace) => new RandomPermutationCreator().CreateCandidate(random, searchSpace));
        var parameters = new TravelingSalesmanExperimentParameters { Creator = creator, Iterations = 1, PopulationSize = 2 };

        var results = PythonGenealogyAnalysis.RunTravelingSalesmanConfigurable(file.Path, parameters, Repetitions);

        results.Length.ShouldBe(Repetitions);
        creator.SearchSpaces.Count.ShouldBe(1);
    }

    [Fact]
    public void RunSymbolicRegressionConfigurable_RunsEveryRepetitionOnOneProblem()
    {
        using var file = new TemporaryFile(".csv", "x,y\n1,1\n2,4\n3,9\n4,16\n");
        var creator = new RecordingCreator<ExpressionTree, ExpressionTreeSearchSpace>((random, searchSpace) => new ProbabilisticTreeCreator().CreateCandidate(random, searchSpace));
        var parameters = new SymRegExperimentParameters { Creator = creator, Iterations = 1, PopulationSize = 2, TrainingSplit = 1.0 };

        var results = PythonGenealogyAnalysis.RunSymbolicRegressionConfigurable(file.Path, parameters, Repetitions);

        results.Length.ShouldBe(Repetitions);
        creator.SearchSpaces.Count.ShouldBe(1);
    }

    private sealed record RecordingCreator<TCandidate, TSearchSpace>(Func<IRandomNumberGenerator, TSearchSpace, TCandidate> Creation)
        : SingleCandidateCreator<TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        // Compared by reference, because equal search spaces of different problems are equal records.
        public ConcurrentDictionary<object, bool> SearchSpaces { get; } = new(ReferenceEqualityComparer.Instance);

        public override TCandidate CreateCandidate(IRandomNumberGenerator random, TSearchSpace searchSpace)
        {
            SearchSpaces.TryAdd(searchSpace, true);
            return Creation(random, searchSpace);
        }
    }
}
