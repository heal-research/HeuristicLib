using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Samples the parental interval expanded by <see cref="Alpha"/> at both ends, then clamps to the search space bounds.
/// </summary>
/// <remarks>
/// A negative Alpha narrows the interval, and an inverted interval is sampled between its swapped ends. Positive
/// infinity, or an extension that overflows, cuts the ends at the bounds; negative infinity flips them to the opposite
/// bounds. <c>NaN</c> adds no extension, and equal parent values never extend.
/// <para/>
/// Described as BLX-α by Eshelman and Schaffer (1993), Real-Coded Genetic Algorithms and Interval-Schemata, Foundations
/// of Genetic Algorithms 2.
/// </remarks>
[Configuration("RealVector.BlendAlphaCrossover")]
public record BlendAlphaCrossover : SingleCandidateCrossover<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    /// <summary>
    /// How far the interval extends beyond both parents, as a fraction of the distance between them. The expected value
    /// is nonnegative.
    /// </summary>
    public double Alpha { get; init; } = 0.5;

    public static Parameter<BlendAlphaCrossover, double> AlphaParameter { get; } =
        new(nameof(Alpha), static configuration => configuration.Alpha, static (configuration, value) => configuration with { Alpha = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [AlphaParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public ValueArray<ICandidateInvariant<RealVector>> Requires => [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, searchSpace, Alpha);

    public static RealVector Cross(RealVector parent1, RealVector parent2, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, double alpha = 0.5) =>
        Cross(parent1, parent2, random, searchSpace.Minimum, searchSpace.Maximum, alpha);

    public static RealVector Cross(RealVector parent1, RealVector parent2, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, double alpha = 0.5) =>
        BlendAlphaBetaCrossover.Cross(parent1, parent2, random, minimum, maximum, alpha, alpha);
}
