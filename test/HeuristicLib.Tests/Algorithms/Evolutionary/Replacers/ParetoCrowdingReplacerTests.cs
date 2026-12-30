namespace HEAL.HeuristicLib.Tests.Evolutionary.Replacers;

public class ParetoCrowdingReplacerTests
{
    // One front of five evenly spaced points: the two ends have infinite crowding distance and the three inner points
    // share the same finite distance. count: 3 and 4 end inside the inner tie, which keeps front order.
    [Theory]
    [InlineData(3, new[] { "end-1", "end-2", "inner-1" })]
    [InlineData(4, new[] { "end-1", "end-2", "inner-1", "inner-2" })]
    public void Replace_KeepsEquallyCrowdedCandidatesOfTheLastFrontInFrontOrder(int count, string[] expected)
    {
        var previous = new[]
        {
            EvaluatedCandidate.From("end-1", new ObjectiveVector(0, 4)),
            EvaluatedCandidate.From("inner-1", new ObjectiveVector(1, 3)),
            EvaluatedCandidate.From("inner-2", new ObjectiveVector(2, 2)),
        };
        var offspring = new[]
        {
            EvaluatedCandidate.From("inner-3", new ObjectiveVector(3, 1)),
            EvaluatedCandidate.From("end-2", new ObjectiveVector(4, 0)),
        };

        var result = ParetoCrowdingReplacer.Replace(previous, offspring, MultiObjective.Minimize(2), count, dominateOnEqualities: false);

        result.Select(candidate => candidate.Candidate).ShouldBe(expected);
    }

    [Fact]
    public void Replace_WhenCountExceedsTotal_KeepsLastFrontInFrontOrder()
    {
        var previous = new[]
        {
            EvaluatedCandidate.From("end-1", new ObjectiveVector(0, 4)),
            EvaluatedCandidate.From("inner-1", new ObjectiveVector(1, 3)),
            EvaluatedCandidate.From("inner-2", new ObjectiveVector(2, 2)),
        };
        var offspring = new[]
        {
            EvaluatedCandidate.From("inner-3", new ObjectiveVector(3, 1)),
            EvaluatedCandidate.From("end-2", new ObjectiveVector(4, 0)),
        };

        var expectedOrder = DominationCalculator
            .CalculateAllParetoFronts([.. previous, .. offspring], MultiObjective.Minimize(2), out _, dominateOnEqualQualities: false)
            .SelectMany(front => front)
            .Select(candidate => candidate.Candidate)
            .ToArray();

        var result = ParetoCrowdingReplacer.Replace(
            previous, offspring, MultiObjective.Minimize(2), count: 10, dominateOnEqualities: false);

        result.Select(candidate => candidate.Candidate).ShouldBe(expectedOrder);
    }
}
