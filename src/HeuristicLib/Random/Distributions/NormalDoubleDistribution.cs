namespace HEAL.HeuristicLib;

/// <summary>Samples a normally distributed value.</summary>
/// <remarks>
/// The expected standard deviation is nonnegative and finite. Values are retained as supplied. A negative standard
/// deviation mirrors samples around the mean, a <see cref="double.NaN"/> standard deviation or mean propagates
/// <see cref="double.NaN"/>, and infinite values follow IEEE arithmetic.
/// </remarks>
public sealed record NormalDoubleDistribution(double Mean, double StandardDeviation) : IDistribution<double>
{
    public double Sample(IRandomNumberGenerator random) => random.NextNormal(Mean, StandardDeviation);
}
