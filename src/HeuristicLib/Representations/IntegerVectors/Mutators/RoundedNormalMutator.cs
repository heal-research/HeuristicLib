using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>
/// Adds normal noise with standard deviation <see cref="Sigma"/> to the selected positions, then rounds and clamps
/// to the search space bounds.
/// </summary>
/// <remarks>
/// Described as the Gaussian mutation of evolution strategies by Rechenberg (1973), Evolutionsstrategie: Optimierung
/// technischer Systeme nach Prinzipien der biologischen Evolution, Frommann-Holzboog, and by Schwefel (1981), Numerical
/// Optimization of Computer Models, Wiley. This variant rounds each value to an integer within the search space bounds.
/// </remarks>
[Configuration("IntegerVector.RoundedNormalMutator")]
public record RoundedNormalMutator
    : SingleCandidateMutator<IntegerVector, IntegerVectorSearchSpace>
{
    /// <summary>
    /// Standard deviations per dimension, expected to be nonnegative and finite. A single value applies to every dimension.
    /// </summary>
    /// <remarks>
    /// A negative deviation mirrors the noise. An infinite one moves a selected position to the bound on the side of its
    /// normal sample, and <c>NaN</c> sets it to zero, clamped to the bounds.
    /// </remarks>
    public RealVector Sigma { get; init; } = new(1.0);

    public static Parameter<RoundedNormalMutator, RealVector> SigmaParameter { get; } =
        new(nameof(Sigma), static mutator => mutator.Sigma, static (mutator, value) => mutator with { Sigma = value });

    /// <summary>
    /// The positions to change. An integer is an exact count, which is expected to be nonnegative. A fraction is a
    /// per-position probability, expected in <c>[0, 1]</c>, and <c>1.0</c> means all positions.
    /// </summary>
    /// <remarks>
    /// A negative count and a probability at most zero or <c>NaN</c> change nothing. A count above the vector length and
    /// a probability above one change every position.
    /// </remarks>
    public CountOrFraction Positions { get; init; } = 1.0;

    public static Parameter<RoundedNormalMutator, CountOrFraction> PositionsParameter { get; } =
        new(nameof(Positions), static mutator => mutator.Positions, static (mutator, value) => mutator with { Positions = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [SigmaParameter, PositionsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        if (context.SearchSpace is IntegerVectorSearchSpace searchSpace)
            context.Require(Vector.AreBroadcastableTo(searchSpace.Length, Sigma), SigmaParameter, $"must hold one value or the {searchSpace.Length} values of a candidate, but holds {Sigma.Count}");
    }

    public override IntegerVector MutateCandidate(IntegerVector parent, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Mutate(parent, random, searchSpace, Sigma, Positions);

    public static IntegerVector Mutate(IntegerVector candidate, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace, RealVector sigma, CountOrFraction positions)
    {
        return Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum, sigma, positions);
    }

    public static IntegerVector Mutate(IntegerVector candidate, IRandomNumberGenerator random, IntegerVector minimum, IntegerVector maximum, RealVector sigma, CountOrFraction positions)
    {
        if (!Vector.AreBroadcastableTo(candidate.Count, minimum, maximum, sigma))
            throw new ArgumentException("Minimum, maximum, and sigma must each have length 1 or match the candidate length.");

        IntegerVectorSearchSpace.ThrowIfInvalidBounds(candidate.Count, minimum, maximum);

        var length = candidate.Count;
        int[] result = [.. candidate];
        foreach (var i in random.NextPositions(positions, length))
        {
            var s = sigma.BroadcastAt(i);
            var value = random.NextNormal(candidate[i], s);
            result[i] = IntegerVector.RoundToInteger(value, minimum.BroadcastAt(i), maximum.BroadcastAt(i));
        }

        return length == 0 ? candidate : IntegerVector.FromOwnedArray(result);
    }
}
