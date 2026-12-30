using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Evolutionary.Selectors;

public class LinearRankSelectorTests
{
    [Theory]
    [InlineData(23_170)] // Eight times the last lot no longer fits an int.
    [InlineData(46_341)] // The product before division by two overflows.
    [InlineData(65_536)] // Even the number of lots exceeds int.MaxValue.
    public void LargePopulations_KeepBothEndRanksSelectable(int size)
    {
        var population = Enumerable.Range(0, size).Select(i => EvaluatedCandidate.From(i, new ObjectiveVector((double)i))).ToArray();
        var random = new SequenceRandomNumberGenerator(0, Boundaries.JustBelowOne);

        var selected = LinearRankSelector.Select(population, SingleObjective.Minimize, 2, random);

        selected[0].ShouldBeSameAs(population[^1]);
        selected[1].ShouldBeSameAs(population[0]);
    }

    // Three candidates share six lots: the worst holds lot 0, the middle lots 1 and 2, the best lots 3 to 5.
    // A draw d selects lot floor(6d), so each row sits on one side of a rank edge or at an end of the lots.
    [Theory]
    [InlineData(0.0, 3)]
    [InlineData(0.16666666666666663, 3)]
    [InlineData(0.16666666666666666, 2)]
    [InlineData(0.49999999999999994, 2)]
    [InlineData(0.5, 1)]
    [InlineData(Boundaries.JustBelowOne, 1)]
    public void Select_GivesEachRankAsManyLotsAsItsPosition(double draw, int expected)
    {
        var population = new[]
        {
            EvaluatedCandidate.From(2, new ObjectiveVector(2.0)),
            EvaluatedCandidate.From(1, new ObjectiveVector(1.0)),
            EvaluatedCandidate.From(3, new ObjectiveVector(3.0))
        };

        var selected = LinearRankSelector.Select(population, SingleObjective.Minimize, 1, new SequenceRandomNumberGenerator(draw));

        selected.ShouldHaveSingleItem().Candidate.ShouldBe(expected);
    }
}
