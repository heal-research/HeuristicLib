using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>Draws each element from a normal distribution, clamped to the search space bounds.</summary>
/// <param name="Means">The mean of the distribution, with one value for all elements or one for each.</param>
/// <param name="Sigmas">
/// The standard deviation of the distribution, with one value for all elements or one for each. The expected values are
/// nonnegative and finite.
/// </param>
/// <remarks>
/// A negative deviation mirrors the noise, and an infinite one moves the element to the bound on the side of its normal
/// sample. A <c>NaN</c> mean or deviation makes the element <c>NaN</c>.
/// </remarks>
[Configuration("RealVector.NormalDistributedCreator")]
public record NormalDistributedCreator(RealVector Means, RealVector Sigmas)
    : SingleCandidateCreator<RealVector, BoundedRealVectorSearchSpace>
{
    public static Parameter<NormalDistributedCreator, RealVector> MeansParameter { get; } =
        new(nameof(Means), static creator => creator.Means, static (creator, value) => creator with { Means = value });

    public static Parameter<NormalDistributedCreator, RealVector> SigmasParameter { get; } =
        new(nameof(Sigmas), static creator => creator.Sigmas, static (creator, value) => creator with { Sigmas = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [MeansParameter, SigmasParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        if (context.SearchSpace is not BoundedRealVectorSearchSpace searchSpace)
            return;
        context.Require(Vector.AreBroadcastableTo(searchSpace.Length, Means), MeansParameter, $"must hold one value or the {searchSpace.Length} values of a candidate, but holds {Means.Count}");
        context.Require(Vector.AreBroadcastableTo(searchSpace.Length, Sigmas), SigmasParameter, $"must hold one value or the {searchSpace.Length} values of a candidate, but holds {Sigmas.Count}");
    }

    public override RealVector CreateCandidate(IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Create(random, searchSpace, Means, Sigmas);

    public static RealVector Create(IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, RealVector means, RealVector sigmas) =>
        random.NextRealVectorNormal(searchSpace, means, sigmas);

    public static RealVector Create(
        IRandomNumberGenerator random, int length, RealVector minimum, RealVector maximum, RealVector means, RealVector sigmas)
    {
        BoundedRealVectorSearchSpace.ThrowIfInvalidBounds(length, minimum, maximum);
        return RealVector.Clamp(random.NextRealVectorNormal(means, sigmas, length), minimum, maximum);
    }
}
