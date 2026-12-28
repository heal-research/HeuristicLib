using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>
/// Performs the rounded blend alpha-beta crossover (BLX-a-b) of two integer vectors.<br/>
/// At each position it samples a new value from the interval spanned by both parents, widened by <see cref="Alpha"/>
/// towards the better parent and by <see cref="Beta"/> towards the worse one, then rounds and clamps it to the search
/// space bounds.
/// Parent1 must be the better parent. Use <see cref="OrderedParentPairsSelector{TCandidate}"/> to supply that order.
/// </summary>
/// <remarks>
/// Described as BLX-α-β by Herrera, Lozano and Sánchez (2003), A Taxonomy for the Crossover Operator for Real-Coded
/// Genetic Algorithms: An Experimental Study, International Journal of Intelligent Systems 18(3). This variant rounds
/// each value to an integer within the search space bounds.
/// </remarks>
[Configuration("IntegerVector.RoundedBlendAlphaBetaCrossover")]
public record RoundedBlendAlphaBetaCrossover : SingleCandidateCrossover<IntegerVector, IntegerVectorSearchSpace>
{
    /// <summary>
    /// Widens the sampling interval beyond the better parent, as a fraction of the distance between the parents.
    /// Larger values explore further away from the better parent; zero samples only between the parents. The
    /// expected value is nonnegative.
    /// </summary>
    /// <remarks>
    /// A negative value narrows the interval, and an inverted interval is sampled between its swapped ends. Positive
    /// infinity extends that side to the bound, negative infinity flips it to the opposite bound, and <c>NaN</c> adds
    /// no extension. An interval without a feasible integer falls back to the nearest one to its midpoint.
    /// </remarks>
    public double Alpha { get; init; } = 0.75;

    /// <summary>
    /// Widens the sampling interval beyond the worse parent, as a fraction of the distance between the parents.
    /// It is usually smaller than <see cref="Alpha"/> so the offspring leans towards the better parent. The
    /// expected value is nonnegative.
    /// </summary>
    /// <remarks>
    /// A negative value narrows the interval, and an inverted interval is sampled between its swapped ends. Positive
    /// infinity extends that side to the bound, negative infinity flips it to the opposite bound, and <c>NaN</c> adds
    /// no extension. An interval without a feasible integer falls back to the nearest one to its midpoint.
    /// </remarks>
    public double Beta { get; init; } = 0.25;

    public static Parameter<RoundedBlendAlphaBetaCrossover, double> AlphaParameter { get; } =
        new(nameof(Alpha), static crossover => crossover.Alpha, static (crossover, value) => crossover with { Alpha = value });

    public static Parameter<RoundedBlendAlphaBetaCrossover, double> BetaParameter { get; } =
        new(nameof(Beta), static crossover => crossover.Beta, static (crossover, value) => crossover with { Beta = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [AlphaParameter, BetaParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override IntegerVector CrossParents(Parents<IntegerVector> parents, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, searchSpace, Alpha, Beta);

    public static IntegerVector Cross(
        IntegerVector betterParent, IntegerVector worseParent, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace,
        double alpha, double beta) =>
        Cross(betterParent, worseParent, random, searchSpace.Minimum, searchSpace.Maximum, alpha, beta);

    public static IntegerVector Cross(
        IntegerVector betterParent, IntegerVector worseParent, IRandomNumberGenerator random, IntegerVector minimum, IntegerVector maximum,
        double alpha, double beta)
    {
        IntegerVectorSearchSpace.ThrowIfInvalidBounds(betterParent.Count, minimum, maximum);
        int length = betterParent.Count;
        var result = new int[length];

        for (int i = 0; i < length; i++)
        {
            int minBound = minimum.BroadcastAt(i);
            int maxBound = maximum.BroadcastAt(i);
            var (first, second) = BlendAlphaBetaCrossover.BlendEnds(betterParent[i], worseParent[i], alpha, beta, minBound, maxBound);
            result[i] = SampleInteger(random, first, second, minBound, maxBound);
        }

        return IntegerVector.FromOwnedArray(result);
    }

    // Samples a feasible integer uniformly between the interval ends, taken in either order and cut at the bounds. An
    // interval without a feasible integer rounds its midpoint to the nearest one without drawing.
    private static int SampleInteger(IRandomNumberGenerator random, double first, double second, int minBound, int maxBound)
    {
        var lower = Math.Max(Math.Min(first, second), minBound);
        var upper = Math.Min(Math.Max(first, second), maxBound);
        int lo = IntegerVector.CeilToInteger(lower, minBound, maxBound);
        int hi = IntegerVector.FloorToInteger(upper, minBound, maxBound);
        if (lo > hi)
            return IntegerVector.RoundToInteger((lower + upper) * 0.5, minBound, maxBound);

        return random.NextInt(lo, hi, true);
    }
}
