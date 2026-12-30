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

    [Theory]
    [InlineData(128, 127, 1)]
    [InlineData(128, 128, 9)]
    [InlineData(129, 128, 200)]
    [InlineData(10, 10, 0)]
    [InlineData(10, 10, -1)]
    public void Replace_MatchesStableOrderingAcrossThresholdsAndSpecialValues(
        int previousCount, int offspringCount, int count)
    {
        var rng = RandomNumberGenerator.Create(54321);
        var special = new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity, -0.0, 0.0, 3.0, 3.0 };
        var previous = Enumerable.Range(0, previousCount)
            .Select(i => EvaluatedCandidate.From($"p-{i}", new ObjectiveVector(
                i < special.Length ? special[i] : rng.NextInt(0, 12))))
            .ToArray();
        var offspring = Enumerable.Range(0, offspringCount)
            .Select(i => EvaluatedCandidate.From($"o-{i}", new ObjectiveVector(
                i < special.Length ? special[i] : rng.NextInt(0, 12))))
            .ToArray();

        var objective = SingleObjective.Minimize;
        var expected = previous.Concat(offspring)
            .OrderBy(c => c.ObjectiveVector, objective.GetRequiredTotalOrder())
            .Take(count)
            .Select(c => c.Candidate)
            .ToArray();

        var actual = PlusSelectionReplacer.Replace(previous, offspring, objective, count);

        actual.Select(c => c.Candidate).ShouldBe(expected);
    }
}
