using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.IntegerVectors;

/// <summary>
/// Performs the rounded blend alpha crossover (BLX-a) of two integer vectors.<br/>
/// It creates new offspring by sampling a new value in the range [min_i - d * alpha, max_i + d * alpha) at each position i
/// Here min_i and max_i are the smaller and larger value of the two parents at position i and d is max_i - min_i.
/// </summary>
/// <remarks>
/// Described as BLX-α by Eshelman and Schaffer (1993), Real-Coded Genetic Algorithms and Interval-Schemata, Foundations
/// of Genetic Algorithms 2. This variant rounds each value to an integer within the search space bounds.
/// </remarks>
public record RoundedBlendAlphaCrossover : SingleCandidateCrossover<IntegerVector, IntegerVectorSearchSpace>
{
    /// <summary>
    /// Widens the sampling interval beyond both parents, as a fraction of the distance between them. Larger values
    /// explore further outside the parents; zero samples only between them.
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
        Cross(random, [parents.Parent1, parents.Parent2], searchSpace, Alpha);

    public static IntegerVector Cross(IRandomNumberGenerator random, IReadOnlyList<IntegerVector> parents, IntegerVectorSearchSpace searchSpace, double alpha) =>
        Cross(random, parents, searchSpace.Minimum, searchSpace.Maximum, alpha);

    public static IntegerVector Cross(IRandomNumberGenerator random, IReadOnlyList<IntegerVector> parents, IntegerVector minimum, IntegerVector maximum, double alpha)
    {
        if (parents.Count != 2)
            throw new ArgumentException("Exactly two parents are required.", nameof(parents));
        IntegerVectorSearchSpace.ThrowIfInvalidBounds(parents[0].Count, minimum, maximum);
        var parent1 = parents[0];
        var parent2 = parents[1];

        int length = parent1.Count;
        var result = new int[length];

        for (int i = 0; i < length; i++)
        {
            int p1 = parent1[i];
            int p2 = parent2[i];

            int minBound = minimum[minimum.Count == 1 ? 0 : i];
            int maxBound = maximum[maximum.Count == 1 ? 0 : i];
            var (first, second) = BlendAlphaBetaCrossover.BlendEnds(p1, p2, alpha, alpha, minBound, maxBound);
            result[i] = RoundedBlendAlphaBetaCrossover.SampleInteger(random, first, second, minBound, maxBound);
        }

        return IntegerVector.FromOwnedArray(result);
    }
}
