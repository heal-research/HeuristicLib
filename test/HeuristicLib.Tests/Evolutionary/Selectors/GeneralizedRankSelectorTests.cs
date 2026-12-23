using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Evolutionary.Selectors;

public class GeneralizedRankSelectorTests
{
    // The index is floor((1 + d * ((n + 1)^(1/p) - 1))^p - 1) over the ranks from best to worst. Pressure classes: one
    // splits the draws into equal thirds over all three ranks and NaN acts as one, zero and both infinities always take
    // the best, a larger pressure favours better ranks but still reaches the worst, and a pressure just above zero
    // overflows the scale and saturates at the worst rank.
    [Theory]
    [InlineData(double.NegativeInfinity, 0.99, 1)]
    [InlineData(0.0, 0.5, 1)]
    [InlineData(double.Epsilon, 0.5, 3)]
    [InlineData(1.0, 0.0, 1)]
    [InlineData(1.0, 0.33, 1)]
    [InlineData(1.0, 0.34, 2)]
    [InlineData(1.0, 0.66, 2)]
    [InlineData(1.0, 0.67, 3)]
    [InlineData(1.0, 0.99, 3)]
    [InlineData(double.NaN, 0.99, 3)]
    [InlineData(2.0, 0.4, 1)]
    [InlineData(2.0, 0.5, 2)]
    [InlineData(2.0, 0.99, 3)]
    [InlineData(double.PositiveInfinity, 0.99, 1)]
    public void Select_MapsTheDrawToARankByThePressure(double pressure, double draw, int expected)
    {
        EvaluatedCandidate<int>[] population =
        [
            EvaluatedCandidate.From(2, new ObjectiveVector(2.0)),
            EvaluatedCandidate.From(1, new ObjectiveVector(1.0)),
            EvaluatedCandidate.From(3, new ObjectiveVector(3.0))
        ];

        GeneralizedRankSelector.Select(population, SingleObjective.Minimize, 1, new SequenceRandomNumberGenerator(draw), pressure)
            .ShouldHaveSingleItem().Candidate.ShouldBe(expected);
    }
}
