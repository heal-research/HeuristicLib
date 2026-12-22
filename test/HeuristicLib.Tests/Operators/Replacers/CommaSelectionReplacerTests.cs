using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Replacers;

public class CommaSelectionReplacerTests
{
    // The previous population holds the best candidate overall, which comma selection must discard.
    [Fact]
    public void Replace_KeepsTheBestOffspringAndDiscardsThePreviousPopulation()
    {
        var problem = FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var previous = new[] { EvaluatedCandidate.From(0, new ObjectiveVector(0)) };
        var offspring = new[] { 5, 3, 4 }.Select(value => EvaluatedCandidate.From(value, new ObjectiveVector(value))).ToArray();

        var result = CommaSelectionReplacer.For(problem).Replace(previous, offspring, SingleObjective.Minimize, 2, RandomNumberGenerator.Create(0));

        result.Select(candidate => candidate.Candidate).ShouldBe([3, 4]);
    }
}
