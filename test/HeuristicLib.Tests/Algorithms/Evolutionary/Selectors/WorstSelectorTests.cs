namespace HEAL.HeuristicLib.Tests.Evolutionary.Selectors;

public class WorstSelectorTests
{
    private static readonly EvaluatedCandidate<string>[] Population =
    [
        EvaluatedCandidate.From("good", new ObjectiveVector(1)),
        EvaluatedCandidate.From("bad-1", new ObjectiveVector(3)),
        EvaluatedCandidate.From("middle", new ObjectiveVector(2)),
        EvaluatedCandidate.From("bad-2", new ObjectiveVector(3)),
        EvaluatedCandidate.From("bad-3", new ObjectiveVector(3)),
    ];

    // count: inside the tied worst group for 1 and 2; past it for 4. Equally bad candidates keep population order.
    public static TheoryData<int, string[]> Counts => new()
    {
        { 1, ["bad-1"] },
        { 2, ["bad-1", "bad-2"] },
        { 4, ["bad-1", "bad-2", "bad-3", "middle"] },
    };

    [Theory]
    [MemberData(nameof(Counts))]
    public void Select_KeepsEquallyBadCandidatesInPopulationOrder(int count, string[] expected)
    {
        var selected = WorstSelector.Select(Population, SingleObjective.Minimize, count);

        selected.Select(candidate => candidate.Candidate).ShouldBe(expected);
    }

    [Fact]
    public void Select_OfObjectiveVectors_ReturnsTheIndicesOfEquallyBadVectorsInPopulationOrder()
    {
        var objectiveVectors = Population.Select(candidate => candidate.ObjectiveVector).ToArray();

        WorstSelector.Select(objectiveVectors, SingleObjective.Minimize, 2).ShouldBe([1, 3]);
    }
}
