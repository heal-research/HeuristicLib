using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Tests.Operators.Replacers;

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

    [Fact]
    public void Replace_WithoutElites_NeedsNoTotalOrder()
    {
        var previous = new[] { EvaluatedCandidate.From("previous", new ObjectiveVector(0, 1)) };
        var offspring = new[] { EvaluatedCandidate.From("offspring", new ObjectiveVector(1, 0)) };

        var result = ElitismReplacer.Replace(previous, offspring, MultiObjective.Minimize(2), 1, 0);

        result.Select(candidate => candidate.Candidate).ShouldBe(["offspring"]);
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
}
