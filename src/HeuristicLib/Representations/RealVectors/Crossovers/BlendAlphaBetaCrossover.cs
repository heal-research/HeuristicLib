using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Samples an interval extended by <see cref="Alpha"/> beyond the better parent and <see cref="Beta"/> beyond the worse
/// parent, then clamps to the search space bounds.
/// Parent1 must be the better parent. Use <see cref="OrderedParentPairsSelector{TCandidate}"/> to supply that order.
/// </summary>
/// <remarks>
/// A negative factor narrows the interval, and an inverted interval is sampled between its swapped ends. An infinite
/// factor, or an extension that overflows, cuts that end at the bound on its side; negative infinity flips it to the
/// opposite bound. <c>NaN</c> adds no extension, and equal parent values never extend.
/// <para/>
/// Described as BLX-α-β by Herrera, Lozano and Sánchez (2003), A Taxonomy for the Crossover Operator for Real-Coded
/// Genetic Algorithms: An Experimental Study, International Journal of Intelligent Systems 18(3).
/// </remarks>
[Configuration("RealVector.BlendAlphaBetaCrossover")]
public record BlendAlphaBetaCrossover : SingleCandidateCrossover<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    /// <summary>
    /// How far the interval extends beyond the better parent, as a fraction of the distance between the parents. The
    /// expected value is nonnegative.
    /// </summary>
    public double Alpha { get; init; } = 0.75;

    /// <summary>
    /// How far the interval extends beyond the worse parent, as a fraction of the distance between the parents. The
    /// expected value is nonnegative.
    /// </summary>
    public double Beta { get; init; } = 0.25;

    public static Parameter<BlendAlphaBetaCrossover, double> AlphaParameter { get; } =
        new(nameof(Alpha), static configuration => configuration.Alpha, static (configuration, value) => configuration with { Alpha = value });

    public static Parameter<BlendAlphaBetaCrossover, double> BetaParameter { get; } =
        new(nameof(Beta), static configuration => configuration.Beta, static (configuration, value) => configuration with { Beta = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [AlphaParameter, BetaParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public ValueArray<ICandidateInvariant<RealVector>> Requires => [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, searchSpace, Alpha, Beta);

    public static RealVector Cross(RealVector betterParent, RealVector worseParent, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, double alpha = 0.75, double beta = 0.25) =>
        Cross(betterParent, worseParent, random, searchSpace.Minimum, searchSpace.Maximum, alpha, beta);

    public static RealVector Cross(RealVector betterParent, RealVector worseParent, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, double alpha = 0.75, double beta = 0.25)
    {
        BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(betterParent.Count, minimum, maximum);
        var result = new double[betterParent.Count];
        for (var i = 0; i < result.Length; i++)
        {
            var low = minimum.BroadcastAt(i);
            var high = maximum.BroadcastAt(i);
            var (first, second) = BlendEnds(betterParent[i], worseParent[i], alpha, beta, low, high);
            // One draw per coordinate, also when the interval collapses, so later coordinates keep their draws.
            var sample = RandomExtensions.ScaleToRange(random.NextDouble(), Math.Min(first, second), Math.Max(first, second));
            result[i] = Math.Clamp(sample, low, high);
        }

        return RealVector.FromOwnedArray(result);
    }

    /// <summary>
    /// Computes the ends of the blend interval at one coordinate, extended by <paramref name="alpha"/> beyond the better
    /// value and by <paramref name="beta"/> beyond the worse value.
    /// </summary>
    /// <remarks>
    /// The first end is the one on the side of the lower value, whichever value is better, and the second the one on the
    /// side of the higher value. A negative factor narrows the interval and can invert it, so the first end may exceed
    /// the second. <c>NaN</c> adds no extension, and equal values never extend. An infinite end, from an infinite factor
    /// or an overflowing extension, is cut at the bound on its side, so negative infinity flips to the opposite bound. A
    /// finite end is not clamped to the bounds.
    /// </remarks>
    public static (double First, double Second) BlendEnds(double better, double worse, double alpha, double beta, double low, double high)
    {
        var betterIsLower = better <= worse;
        var lower = Math.Min(better, worse) - Extension(better, worse, betterIsLower ? alpha : beta);
        var upper = Math.Max(better, worse) + Extension(better, worse, betterIsLower ? beta : alpha);
        return (CutInfinite(lower, low, high), CutInfinite(upper, low, high));
    }

    // A zero distance or factor adds nothing, so 0 * infinity never yields NaN, and a NaN factor adds no extension.
    // A distance that overflows is scaled in half units, so a narrowing factor still meets the parents.
    private static double Extension(double better, double worse, double factor)
    {
#pragma warning disable S1244 // exact comparison is the intended semantics here
        if (better == worse || factor == 0 || double.IsNaN(factor))
            return 0;
#pragma warning restore S1244

        var distance = Math.Abs(better - worse);
        return double.IsFinite(distance) ? distance * factor : 2 * (Math.Abs((better * 0.5) - (worse * 0.5)) * factor);
    }

    private static double CutInfinite(double end, double low, double high)
    {
        if (double.IsPositiveInfinity(end))
            return high;

        return double.IsNegativeInfinity(end) ? low : end;
    }
}
