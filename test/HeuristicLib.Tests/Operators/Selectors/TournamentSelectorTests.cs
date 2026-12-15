using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Selectors;

public class TournamentSelectorTests
{
    [Fact]
    public void ParetoCrowdingTournament_KeepsDistancesSeparateForRepeatedCandidates()
    {
        var edge = EvaluatedCandidate.From(0, new ObjectiveVector(0, 2));
        var middle = EvaluatedCandidate.From(1, new ObjectiveVector(1, 1));
        var otherEdge = EvaluatedCandidate.From(2, new ObjectiveVector(2, 0));
        var population = new[] { edge, middle, otherEdge, middle };
        // Compare positions (0,1), (3,3), (1,0). Position 3 is alone on the second front.
        var random = new SequenceRandomNumberGenerator(0, 0.25, 0.75, 0.75, 0.25, 0);

        var selected = ParetoCrowdingTournamentSelector.Select(population, MultiObjective.Minimize(2),
            3, random, dominateOnEqualities: true);

        selected.ShouldBe([edge, middle, edge]);
    }

    [Fact]
    public void ParetoCrowdingTournament_ResolvesATieInASingletonPopulation()
    {
        var only = EvaluatedCandidate.From(1, new ObjectiveVector(1, 2));
        var selected = ParetoCrowdingTournamentSelector.Select(new[] { only }, MultiObjective.Minimize(2),
            1, new SequenceRandomNumberGenerator(0, 0), dominateOnEqualities: true);

        selected.ShouldHaveSingleItem().ShouldBeSameAs(only);
    }

    private static readonly EvaluatedCandidate<int>[] Population =
    [
        EvaluatedCandidate.From(2, new ObjectiveVector(2.0)),
        EvaluatedCandidate.From(1, new ObjectiveVector(1.0)),
        EvaluatedCandidate.From(3, new ObjectiveVector(3.0))
    ];

    // The draws 0.9 and 0.0 pick the worst and then the first candidate. Sizes below one act as one, a single uniform pick.
    public static TheoryData<int, int> SizesAndWinners => new()
    {
        { int.MinValue, 3 },
        { -1, 3 },
        { 0, 3 },
        { 1, 3 },
        { 2, 2 }
    };

    [Theory]
    [MemberData(nameof(SizesAndWinners))]
    public void Tournament_SelectsTheBestOfItsParticipants(int tournamentSize, int expected)
    {
        TournamentSelector.Select(Population, SingleObjective.Minimize, 1, new SequenceRandomNumberGenerator(0.9, 0.0), tournamentSize)
            .ShouldHaveSingleItem().Candidate.ShouldBe(expected);
    }

    // Candidate 2 trades one objective for the other with both 1 and 3, and 1 dominates 3. The draws 0.0, 0.4 and 0.7
    // pick the candidates 1, 2 and 3.
    [Theory]
    [InlineData(new[] { 0.0, 0.4 }, 1)]
    [InlineData(new[] { 0.4, 0.0 }, 2)]
    [InlineData(new[] { 0.7, 0.0 }, 1)]
    [InlineData(new[] { 0.7, 0.4, 0.0 }, 1)]
    public void Tournament_WithoutATotalOrder_SelectsAParticipantThatNoOtherDominates(double[] draws, int expected)
    {
        EvaluatedCandidate<int>[] population =
        [
            EvaluatedCandidate.From(1, new ObjectiveVector(2.0, 2.0)),
            EvaluatedCandidate.From(2, new ObjectiveVector(1.0, 4.0)),
            EvaluatedCandidate.From(3, new ObjectiveVector(3.0, 3.0))
        ];

        TournamentSelector.Select(population, MultiObjective.Minimize(2), 1, new SequenceRandomNumberGenerator(draws), draws.Length)
            .ShouldHaveSingleItem().Candidate.ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(SizesAndWinners))]
    public void ParetoCrowdingTournament_SelectsTheBestRankOfItsParticipants(int tournamentSize, int expected)
    {
        ParetoCrowdingTournamentSelector.Select(Population, SingleObjective.Minimize, 1, new SequenceRandomNumberGenerator(0.9, 0.0), false, tournamentSize)
            .ShouldHaveSingleItem().Candidate.ShouldBe(expected);
    }
}
