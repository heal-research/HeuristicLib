namespace HEAL.HeuristicLib.Tests.Evolutionary.Replacers;

public class ElitismReplacerTests
{
    // A request above the available previous candidates leaves places for offspring.
    public static TheoryData<int, int, string[]> EliteCounts => new()
    {
        { -1, 2, ["offspring-1", "offspring-2"] },
        { 0, 2, ["offspring-1", "offspring-2"] },
        { 1, 3, ["previous-1", "offspring-1", "offspring-2"] },
        { 2, 3, ["previous-1", "previous-2", "offspring-1"] },
        { 3, 3, ["previous-1", "previous-2", "previous-3"] },
        { 4, 3, ["previous-1", "previous-2", "previous-3"] },
        { 4, 2, ["previous-1", "previous-2"] },
        { 4, 4, ["previous-1", "previous-2", "previous-3", "offspring-1"] },
        { 1, 0, [] },
    };

    // elites as a share of the requested count, not of the 3 previous candidates or the 2 offspring: none for NaN or
    // share <= 0; rounded up for share > 0, capped by the request and by the previous population
    public static TheoryData<double, int, string[]> EliteShares => new()
    {
        { double.NaN, 2, ["offspring-1", "offspring-2"] },
        { -0.5, 2, ["offspring-1", "offspring-2"] },
        { 0.0, 2, ["offspring-1", "offspring-2"] },
        { 0.05, 1, ["previous-1"] },
        { 0.5, 2, ["previous-1", "offspring-1"] },
        { 0.5, 4, ["previous-1", "previous-2", "offspring-1", "offspring-2"] },
        { 1.0, 2, ["previous-1", "previous-2"] },
        { 1.0, 4, ["previous-1", "previous-2", "previous-3", "offspring-1"] },
        { double.PositiveInfinity, 2, ["previous-1", "previous-2"] },
        { 0.5, 0, [] },
    };

    [Theory]
    [MemberData(nameof(EliteCounts))]
    public void Replace_TakesTheBestAvailablePreviousCandidatesAndFillsFromOffspring(int elites, int count, string[] expected)
    {
        ShouldReplace(elites, count, expected);
    }

    [Theory]
    [MemberData(nameof(EliteShares))]
    public void Replace_TakesAShareOfTheRequestedCount(double share, int count, string[] expected)
    {
        ShouldReplace(share, count, expected);
    }

    private static void ShouldReplace(CountOrFraction elites, int count, string[] expected)
    {
        var previous = new[]
        {
            EvaluatedCandidate.From("previous-2", new ObjectiveVector(1)),
            EvaluatedCandidate.From("previous-3", new ObjectiveVector(2)),
            EvaluatedCandidate.From("previous-1", new ObjectiveVector(0)),
        };
        var offspring = new[]
        {
            EvaluatedCandidate.From("offspring-1", new ObjectiveVector(3)),
            EvaluatedCandidate.From("offspring-2", new ObjectiveVector(4)),
        };

        var result = ElitismReplacer.Replace(previous, offspring, SingleObjective.Minimize, count, elites);

        result.Select(candidate => candidate.Candidate).ShouldBe(expected);
    }

    // Without a total order, the first offspring survive if there are more than places.
    [Theory]
    [InlineData(0, new string[0])]
    [InlineData(1, new[] { "offspring-1" })]
    [InlineData(2, new[] { "offspring-1", "offspring-2" })]
    [InlineData(3, new[] { "offspring-1", "offspring-2" })]
    public void Replace_WithoutElites_NeedsNoTotalOrder(int count, string[] expected)
    {
        var previous = new[] { EvaluatedCandidate.From("previous", new ObjectiveVector(0, 1)) };
        var offspring = new[]
        {
            EvaluatedCandidate.From("offspring-1", new ObjectiveVector(1, 0)),
            EvaluatedCandidate.From("offspring-2", new ObjectiveVector(0, 0)),
        };

        var result = ElitismReplacer.Replace(previous, offspring, MultiObjective.Minimize(2), count, 0);

        result.Select(candidate => candidate.Candidate).ShouldBe(expected);
    }

    [Fact]
    public void Replace_KeepsAnEliteBeforeAnEquallyGoodOffspring()
    {
        var previous = new[] { EvaluatedCandidate.From("previous", new ObjectiveVector(0)) };
        var offspring = new[] { EvaluatedCandidate.From("offspring", new ObjectiveVector(0)) };

        var result = ElitismReplacer.Replace(previous, offspring, SingleObjective.Minimize, 1, 1);

        result.Select(candidate => candidate.Candidate).ShouldBe(["previous"]);
    }

    // With more candidates than places, the best survive. An elite leaves only for better offspring.
    [Theory]
    [InlineData(0, 2, new[] { "offspring-0", "offspring-2" })]
    [InlineData(1, 3, new[] { "offspring-0", "previous-1", "offspring-2" })]
    [InlineData(1, 1, new[] { "offspring-0" })]
    [InlineData(2, 3, new[] { "offspring-0", "previous-1", "offspring-2" })]
    [InlineData(1, 4, new[] { "previous-1", "offspring-4", "offspring-0", "offspring-2" })]
    public void Replace_KeepsTheBestOfElitesAndSurplusOffspring(int elites, int count, string[] expected)
    {
        var previous = new[]
        {
            EvaluatedCandidate.From("previous-3", new ObjectiveVector(3)),
            EvaluatedCandidate.From("previous-1", new ObjectiveVector(1)),
        };
        var offspring = new[]
        {
            EvaluatedCandidate.From("offspring-4", new ObjectiveVector(4)),
            EvaluatedCandidate.From("offspring-0", new ObjectiveVector(0)),
            EvaluatedCandidate.From("offspring-2", new ObjectiveVector(2)),
        };

        var result = ElitismReplacer.Replace(previous, offspring, SingleObjective.Minimize, count, elites);

        result.Select(candidate => candidate.Candidate).ShouldBe(expected);
    }

    // elites: 1 takes the single-scan path, 2 the sort. Equally good previous candidates keep population order.
    [Theory]
    [InlineData(1, new[] { "best-1", "offspring-1", "offspring-2" })]
    [InlineData(2, new[] { "best-1", "best-2", "offspring-1" })]
    public void Replace_KeepsEquallyGoodElitesInPopulationOrder(int elites, string[] expected)
    {
        var previous = new[]
        {
            EvaluatedCandidate.From("worse", new ObjectiveVector(1)),
            EvaluatedCandidate.From("best-1", new ObjectiveVector(0)),
            EvaluatedCandidate.From("best-2", new ObjectiveVector(0)),
        };
        var offspring = new[]
        {
            EvaluatedCandidate.From("offspring-1", new ObjectiveVector(3)),
            EvaluatedCandidate.From("offspring-2", new ObjectiveVector(4)),
        };

        var result = ElitismReplacer.Replace(previous, offspring, SingleObjective.Minimize, 3, elites);

        result.Select(candidate => candidate.Candidate).ShouldBe(expected);
    }

    [Fact]
    public void Replace_RejectsNegativeCount()
    {
        var previous = new[] { EvaluatedCandidate.From("a", new ObjectiveVector(1)) };
        var offspring = new[] { EvaluatedCandidate.From("b", new ObjectiveVector(2)) };

        Should.Throw<ArgumentOutOfRangeException>(() =>
            ElitismReplacer.Replace(previous, offspring, SingleObjective.Minimize, count: -1, elites: 1));
    }

    [Theory]
    [InlineData(20, 1, 10, 20)]
    [InlineData(20, 2, 10, 20)]
    [InlineData(20, 8, 10, 20)]
    [InlineData(20, 9, 10, 20)]
    [InlineData(255, 9, 255, 255)]
    [InlineData(256, 12, 256, 256)]
    [InlineData(257, 15, 257, 300)]
    [InlineData(257, 9, 300, 100)]
    public void Replace_MatchesStableOrderingAcrossThresholdsAndSpecialValues(
        int previousCount, int elites, int count, int offspringCount)
    {
        var rng = RandomNumberGenerator.Create(12345);
        var special = new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity, -0.0, 0.0, 1.0, 1.0, 2.0 };
        var previous = Enumerable.Range(0, previousCount)
            .Select(i => EvaluatedCandidate.From($"p-{i}", new ObjectiveVector(
                i < special.Length ? special[i] : rng.NextInt(0, 15))))
            .ToArray();
        var offspring = Enumerable.Range(0, offspringCount)
            .Select(i => EvaluatedCandidate.From($"o-{i}", new ObjectiveVector(
                i < special.Length ? special[i] : rng.NextInt(0, 15))))
            .ToArray();

        var objective = SingleObjective.Minimize;
        var order = objective.GetRequiredTotalOrder();
        var eliteCount = Math.Clamp(CountOrFraction.FromCount(elites).ToCount(count), 0, count);
        var expectedElites = previous.OrderBy(c => c.ObjectiveVector, order).Take(eliteCount);
        var combined = expectedElites.Concat(offspring).ToArray();
        var expected = combined.Length <= count
            ? combined
            : combined.OrderBy(c => c.ObjectiveVector, order).Take(count).ToArray();

        var actual = ElitismReplacer.Replace(previous, offspring, objective, count, elites);

        actual.Select(c => c.Candidate).ShouldBe(expected.Select(c => c.Candidate));
    }
}
