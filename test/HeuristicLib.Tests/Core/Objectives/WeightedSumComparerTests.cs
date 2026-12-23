namespace HEAL.HeuristicLib.Tests.Core.Objectives;

public class WeightedSumComparerTests
{
    [Fact]
    public void DefaultWeights_CountEveryObjectiveEquallyInItsDirection()
    {
        var comparer = new WeightedSumComparer([ObjectiveDirection.Minimize, ObjectiveDirection.Maximize]);

        // 5 - 9 = -4 is better than 3 - 5 = -2, although the first objective alone prefers the other vector.
        comparer.Compare(new ObjectiveVector(5.0, 9.0), new ObjectiveVector(3.0, 5.0)).ShouldBeLessThan(0);
        comparer.Compare(new ObjectiveVector(3.0, 5.0), new ObjectiveVector(5.0, 9.0)).ShouldBeGreaterThan(0);
        comparer.Compare(new ObjectiveVector(5.0, 9.0), new ObjectiveVector(1.0, 5.0)).ShouldBe(0);
    }

    // The first vector is one better in the first objective and two worse in the second, so a weight ratio of two is
    // the point where the preference turns. The ratios cover both sides of it and the tie.
    [Theory]
    [InlineData(1.0, 1.0, 1)]
    [InlineData(2.0, 1.0, 0)]
    [InlineData(3.0, 1.0, -1)]
    [InlineData(3.0, 2.0, 1)]
    public void Weights_DecideHowObjectivesTradeOff(double firstWeight, double secondWeight, int expectedSign)
    {
        var comparer = new WeightedSumComparer([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize], [firstWeight, secondWeight]);

        Math.Sign(comparer.Compare(new ObjectiveVector(1.0, 4.0), new ObjectiveVector(2.0, 2.0))).ShouldBe(expectedSign);
    }

    [Fact]
    public void Construction_RejectsAWeightCountThatDiffersFromTheObjectives()
    {
        Should.Throw<ArgumentException>(() => new WeightedSumComparer([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize], [1.0]));
    }
}
