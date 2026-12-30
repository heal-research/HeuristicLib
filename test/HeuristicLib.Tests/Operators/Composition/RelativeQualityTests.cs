namespace HEAL.HeuristicLib.Tests.Composition.Operators;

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

    // Double.NaN carries a sign bit, which must not turn a failed evaluation into the best value.
    [Theory]
    [InlineData(RelativeQualityZeroBestKnownPolicy.SignedInfinity, 0.0)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.Difference, 0.0)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.NaN, 0.0)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.SignedInfinity, 2.0)]
    public void Normalize_KeepsNaN(RelativeQualityZeroBestKnownPolicy policy, double bestKnown)
    {
        RelativeQuality.Normalize(new ObjectiveVector(double.NaN), new ObjectiveVector(bestKnown), policy)[0].ShouldBe(double.NaN);
    }

    [Theory]
    [InlineData(RelativeQualityZeroBestKnownPolicy.SignedInfinity, 0.0)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.SignedInfinity, 5.0)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.Difference, 5.0)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.NaN, 5.0)]
    public void Normalize_ReturnsNaNWhenBestKnownIsNaN(RelativeQualityZeroBestKnownPolicy policy, double observed)
    {
        RelativeQuality.Normalize(new ObjectiveVector(observed), new ObjectiveVector(double.NaN), policy)[0].ShouldBe(double.NaN);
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
