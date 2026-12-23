namespace HEAL.HeuristicLib.Tests.Core.Analysis;

public class RankingTests
{
    // Five values keep the median apart from both ends and from its neighbours. The best is the end the direction prefers.
    [Theory]
    [InlineData(ObjectiveDirection.Minimize, 1.0, 9.0)]
    [InlineData(ObjectiveDirection.Maximize, 9.0, 1.0)]
    public void BestMedianWorst_RanksUnorderedValuesByTheObjectiveDirection(ObjectiveDirection direction, double best, double worst)
    {
        var objective = SingleObjective.Create(direction);
        ObjectiveVector[] vectors = [.. new[] { 4.0, 9.0, 1.0, 6.0, 2.0 }.Select(value => new ObjectiveVector(value))];

        var ofVectors = vectors.BestMedianWorst(objective);
        var ofCandidates = vectors.Select(vector => EvaluatedCandidate.From((int)vector[0], vector)).ToArray().BestMedianWorst(objective);

        ofVectors.ShouldBe(new BestMedianWorst(new ObjectiveVector(best), new ObjectiveVector(4.0), new ObjectiveVector(worst)));
        ofCandidates.Best.Candidate.ShouldBe((int)best);
        ofCandidates.Median.Candidate.ShouldBe(4);
        ofCandidates.Worst.Candidate.ShouldBe((int)worst);
    }

    // The middle values of four are 2 and 4. As for MedianObjectiveVectorAggregator, the worse one is the median.
    [Theory]
    [InlineData(ObjectiveDirection.Minimize, 4.0)]
    [InlineData(ObjectiveDirection.Maximize, 2.0)]
    public void BestMedianWorst_TakesTheWorseOfTwoMiddleValues(ObjectiveDirection direction, double median)
    {
        var objective = SingleObjective.Create(direction);
        ObjectiveVector[] vectors = [new(4.0), new(9.0), new(1.0), new(2.0)];

        var ofVectors = vectors.BestMedianWorst(objective);
        var ofCandidates = vectors.Select(vector => EvaluatedCandidate.From((int)vector[0], vector)).ToArray().BestMedianWorst(objective);

        ofVectors.Median.ShouldBe(new ObjectiveVector(median));
        ofCandidates.Median.Candidate.ShouldBe((int)median);
    }
}
