namespace HEAL.HeuristicLib.Random;

/// <summary>Samples a uniformly distributed value between a minimum and a maximum.</summary>
/// <remarks>
/// Rounding can return the maximum itself: rarely over ordinary ranges, and often when only a few values lie between the
/// bounds.
/// Bounds are retained as supplied and use collapsed-range semantics: when the maximum is at most the minimum, the
/// minimum is returned without consuming a random draw. A <see cref="double.NaN"/> bound propagates
/// <see cref="double.NaN"/> and infinite bounds follow IEEE arithmetic.
/// </remarks>
public sealed record UniformDoubleDistribution(double Minimum, double Maximum) : IDistribution<double>
{
    public double Sample(IRandomNumberGenerator random) => random.NextDouble(Minimum, Maximum);
}
