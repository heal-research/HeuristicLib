using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>
/// Performs the rounded blend alpha crossover (BLX-a) of two integer vectors. At each position it samples a new value
/// from the interval spanned by both parents, widened by <see cref="Alpha"/> at both ends, then rounds and clamps it to
/// the search space bounds.
/// </summary>
/// <remarks>
/// Described as BLX-α by Eshelman and Schaffer (1993), Real-Coded Genetic Algorithms and Interval-Schemata, Foundations
/// of Genetic Algorithms 2. This variant rounds each value to an integer within the search space bounds.
/// </remarks>
[Configuration("IntegerVector.RoundedBlendAlphaCrossover")]
public record RoundedBlendAlphaCrossover : SingleCandidateCrossover<IntegerVector, IntegerVectorSearchSpace>
{
    /// <summary>
    /// Widens the sampling interval beyond both parents, as a fraction of the distance between them. Larger values
    /// explore further outside the parents; zero samples only between them. The expected value is nonnegative.
    /// </summary>
    /// <remarks>
    /// A negative value narrows the interval, and an inverted interval is sampled between its swapped ends. Positive
    /// infinity extends both sides to the bounds, negative infinity flips them to the opposite bounds, and <c>NaN</c>
    /// adds no extension. An interval without a feasible integer falls back to the nearest one to its midpoint.
    /// </remarks>
    public double Alpha { get; init; } = 0.5;

    public static Parameter<RoundedBlendAlphaCrossover, double> AlphaParameter { get; } =
        new(nameof(Alpha), static crossover => crossover.Alpha, static (crossover, value) => crossover with { Alpha = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [AlphaParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override IntegerVector CrossParents(Parents<IntegerVector> parents, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Cross([parents.Parent1, parents.Parent2], random, searchSpace, Alpha);

    public static IntegerVector Cross(
        IReadOnlyList<IntegerVector> parents, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace, double alpha) =>
        Cross(parents, random, searchSpace.Minimum, searchSpace.Maximum, alpha);

    public static IntegerVector Cross(
        IReadOnlyList<IntegerVector> parents, IRandomNumberGenerator random, IntegerVector minimum, IntegerVector maximum, double alpha)
    {
        if (parents.Count != 2)
            throw new ArgumentException("Exactly two parents are required.", nameof(parents));

        return RoundedBlendAlphaBetaCrossover.Cross(parents[0], parents[1], random, minimum, maximum, alpha, alpha);
    }
}
