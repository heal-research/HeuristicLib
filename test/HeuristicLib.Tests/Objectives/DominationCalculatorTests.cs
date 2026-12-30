namespace HEAL.HeuristicLib.Tests.Objectives;

public class DominationCalculatorTests
{
    [Fact]
    public void Singleton_IsTheEntireFirstFront()
    {
        var only = EvaluatedCandidate.From(1, new ObjectiveVector(1.0));
        var population = new[] { only };

        DominationCalculator.CalculateBestParetoFront(population, SingleObjective.Minimize)
            .ShouldHaveSingleItem().ShouldBeSameAs(only);
        var fronts = DominationCalculator.CalculateAllParetoFronts(population, SingleObjective.Minimize, out var ranks);
        fronts.ShouldHaveSingleItem().ShouldHaveSingleItem().ShouldBeSameAs(only);
        ranks.ShouldBe([0]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RepeatedReference_RanksEachOccurrenceIndependently(bool dominateOnEquals)
    {
        var better = EvaluatedCandidate.From(1, new ObjectiveVector(1.0));
        var worse = EvaluatedCandidate.From(2, new ObjectiveVector(2.0));
        var population = new[] { better, better, worse };

        var fronts = DominationCalculator.CalculateAllParetoFronts(population, SingleObjective.Minimize, out var ranks, dominateOnEquals);

        ranks.ShouldBe(dominateOnEquals ? new[] { 0, 1, 2 } : new[] { 0, 0, 1 });
        fronts.SelectMany(front => front).ShouldBe(population);
        fronts[^1].ShouldHaveSingleItem().ShouldBeSameAs(worse);
    }

    [Fact]
    public void IncomparableCandidates_KeepTheExistingTraversalOrder()
    {
        var objective = MultiObjective.Minimize(2);
        var population = Enumerable.Range(0, 3).Select(i => EvaluatedCandidate.From(i, new ObjectiveVector(i, 2 - i))).ToArray();

        var best = DominationCalculator.CalculateBestParetoFront(population, objective);
        var fronts = DominationCalculator.CalculateAllParetoFronts(population, objective, out var ranks);

        best.Select(item => item.Candidate).ShouldBe([0, 2, 1]);
        fronts.ShouldHaveSingleItem().ShouldBe(best);
        ranks.ShouldBe([0, 0, 0]);
    }

    [Fact]
    public void CalculateFrontIndices_LeavesUncollectedCandidatesWithNegativeRank()
    {
        var population = Enumerable.Range(0, 5)
            .Select(i => EvaluatedCandidate.From(i, new ObjectiveVector(i)))
            .ToArray();

        var fronts = DominationCalculator.CalculateFrontIndices(
            population, SingleObjective.Minimize, out var ranks, dominateOnEqualQualities: true, maxCount: 2);

        fronts.Count.ShouldBe(2);
        ranks.ShouldBe([0, 1, -1, -1, -1]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CalculateBestParetoFront_MatchesFirstFrontOfCalculateAllParetoFronts(bool dominateOnEquals)
    {
        var rng = RandomNumberGenerator.Create(777);
        var objective = MultiObjective.Minimize(3);
        var population = Enumerable.Range(0, 60)
            .Select(i => EvaluatedCandidate.From(i, new ObjectiveVector(
                i % 15 == 0 ? double.NaN : rng.NextInt(0, 6),
                rng.NextInt(0, 6),
                rng.NextInt(0, 6))))
            .ToArray();

        var best = DominationCalculator.CalculateBestParetoFront(population, objective, dominateOnEquals);
        var all = DominationCalculator.CalculateAllParetoFronts(population, objective, out _, dominateOnEquals);

        best.ShouldBe(all[0]);
    }
}
