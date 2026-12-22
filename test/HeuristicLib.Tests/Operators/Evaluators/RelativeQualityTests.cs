namespace HEAL.HeuristicLib.Tests.Operators.Evaluators;

public class RelativeQualityTests
{
    // The relative difference is undefined for a best-known value of zero. Both signs matter because the infinities
    // rank at opposite ends.
    [Theory]
    [InlineData(RelativeQualityZeroBestKnownPolicy.SignedInfinity, 3.0, double.PositiveInfinity)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.SignedInfinity, -3.0, double.NegativeInfinity)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.Difference, 3.0, 3.0)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.Difference, -3.0, -3.0)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.NaN, 3.0, double.NaN)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.NaN, -3.0, double.NaN)]
    public void Normalize_AppliesThePolicyWhenTheBestKnownValueIsZero(RelativeQualityZeroBestKnownPolicy policy, double observed, double expected)
    {
        var result = RelativeQuality.Normalize(new ObjectiveVector(observed), new ObjectiveVector(0.0), policy);

        result[0].ShouldBe(expected);
    }

    [Theory]
    [InlineData(RelativeQualityZeroBestKnownPolicy.SignedInfinity)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.Difference)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.NaN)]
    public void Normalize_ReportsNoDeviationWhenAZeroOptimumIsReached(RelativeQualityZeroBestKnownPolicy policy)
    {
        var result = RelativeQuality.Normalize(new ObjectiveVector(0.0), new ObjectiveVector(0.0), policy);

        result[0].ShouldBe(0.0);
    }
}
