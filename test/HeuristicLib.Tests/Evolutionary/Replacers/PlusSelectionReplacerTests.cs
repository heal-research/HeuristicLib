namespace HEAL.HeuristicLib.Tests.Evolutionary.Replacers;

public class PlusSelectionReplacerTests
{
    // count: 2 ends inside the tie between a previous candidate and an offspring, 3 takes both. The previous candidate
    // comes first because previous candidates precede offspring in the combined population.
    [Theory]
    [InlineData(2, new[] { "offspring-best", "previous-tied" })]
    [InlineData(3, new[] { "offspring-best", "previous-tied", "offspring-tied" })]
    public void Replace_KeepsEquallyGoodPreviousCandidatesBeforeOffspring(int count, string[] expected)
    {
        var previous = new[]
        {
            EvaluatedCandidate.From("previous-worst", new ObjectiveVector(2)),
            EvaluatedCandidate.From("previous-tied", new ObjectiveVector(1)),
        };
        var offspring = new[]
        {
            EvaluatedCandidate.From("offspring-tied", new ObjectiveVector(1)),
            EvaluatedCandidate.From("offspring-best", new ObjectiveVector(0)),
        };

        var result = PlusSelectionReplacer.Replace(previous, offspring, SingleObjective.Minimize, count);

        result.Select(candidate => candidate.Candidate).ShouldBe(expected);
    }
}
