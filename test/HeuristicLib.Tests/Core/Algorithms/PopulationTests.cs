namespace HEAL.HeuristicLib.Tests.Core.Algorithms;

public class PopulationTests
{
    [Fact]
    public void Constructor_SnapshotsEvaluatedCandidates()
    {
        var first = EvaluatedCandidate.From(1, new ObjectiveVector(1.0));
        var candidates = new List<EvaluatedCandidate<int>> { first };
        var population = new Population<int>(candidates);

        candidates.Clear();

        population.EvaluatedCandidates.ShouldBe([first]);
    }

    [Fact]
    public void From_SnapshotsEvaluatedCandidates()
    {
        var first = EvaluatedCandidate.From(1, new ObjectiveVector(1.0));
        var candidates = new List<EvaluatedCandidate<int>> { first };
        var population = Population.From(candidates);

        candidates[0] = EvaluatedCandidate.From(2, new ObjectiveVector(2.0));

        population.EvaluatedCandidates.ShouldBe([first]);
    }

    // Lengths 0, 1 and 2, so that a candidate is missed, repeated or misplaced.
    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 7 })]
    [InlineData(new[] { 7, 3 })]
    public void Candidates_ListsTheCandidatesInOrder(int[] candidates)
    {
        var population = Population.From(candidates, candidates.Select(candidate => new ObjectiveVector(candidate)));

        population.Candidates.ShouldBe(candidates);
    }
}
