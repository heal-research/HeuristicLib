namespace HEAL.HeuristicLib.Tests.Core.Objectives;

// The first objective is minimized and the second maximized, so a front rises: each better first value costs a lower
// second one. The names give the first and second objective value.
public class ParetoFrontUpdateTests
{
    private static readonly ObjectiveDirections Objective = MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize);

    // In order: dominates one member, dominates all, dominates none, is dominated by one.
    [Theory]
    [InlineData(2, 6, new[] { "1/1", "5/9", "new" }, true)]
    [InlineData(1, 9, new[] { "new" }, true)]
    [InlineData(4, 7, new[] { "1/1", "3/5", "5/9", "new" }, true)]
    [InlineData(4, 4, new[] { "1/1", "3/5", "5/9" }, false)]
    public void Add_KeepsExactlyTheNondominatedCandidates(double first, double second, string[] expected, bool accepted)
    {
        var front = CreateFront();
        var candidate = Candidate("new", first, second);

        var copy = DominationCalculator.AddToParetoFront(front, candidate, Objective);
        front.Select(member => member.Candidate).ShouldBe(["1/1", "3/5", "5/9"]);
        DominationCalculator.TryAddToParetoFrontInPlace(front, candidate, Objective).ShouldBe(accepted);

        copy.Select(member => member.Candidate).ShouldBe(expected);
        front.Select(member => member.Candidate).ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, new[] { "1/1", "5/9", "new" })]
    [InlineData(false, new[] { "1/1", "3/5", "5/9", "new" })]
    public void Add_ReplacesAnEqualMemberOnlyWhenEqualQualitiesDominate(bool dominateOnEqualQualities, string[] expected)
    {
        var front = CreateFront();
        var candidate = Candidate("new", 3, 5);

        var copy = DominationCalculator.AddToParetoFront(front, candidate, Objective, dominateOnEqualQualities);
        DominationCalculator.TryAddToParetoFrontInPlace(front, candidate, Objective, dominateOnEqualQualities).ShouldBeTrue();

        copy.Select(member => member.Candidate).ShouldBe(expected);
        front.Select(member => member.Candidate).ShouldBe(expected);
    }

    // "4/4" is dominated by "3/5". The repeated "1/1" counts once.
    [Fact]
    public void ExtractFrom_KeepsEachNondominatedItemOnce()
    {
        EvaluatedCandidate<string>[] population = [Candidate("4/4", 4, 4), .. CreateFront(), Candidate("1/1", 1, 1)];

        ParetoFront.ExtractFrom(population, Objective).Select(member => member.Candidate).ShouldBe(["1/1", "3/5", "5/9"]);
        ParetoFront.ExtractFrom(population, member => member.ObjectiveVector, Objective).Select(member => member.Candidate).ShouldBe(["1/1", "3/5", "5/9"]);
    }

    private static List<EvaluatedCandidate<string>> CreateFront()
    {
        return [Candidate("1/1", 1, 1), Candidate("3/5", 3, 5), Candidate("5/9", 5, 9)];
    }

    private static EvaluatedCandidate<string> Candidate(string name, double first, double second)
    {
        return EvaluatedCandidate.From(name, new ObjectiveVector(first, second));
    }
}
