using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Selectors;

public class TournamentSelectorTests
{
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

    [Theory]
    [MemberData(nameof(SizesAndWinners))]
    public void ParetoCrowdingTournament_SelectsTheBestRankOfItsParticipants(int tournamentSize, int expected)
    {
        ParetoCrowdingTournamentSelector.Select(Population, SingleObjective.Minimize, 1, new SequenceRandomNumberGenerator(0.9, 0.0), false, tournamentSize)
            .ShouldHaveSingleItem().Candidate.ShouldBe(expected);
    }
}
