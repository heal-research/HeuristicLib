using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>Draws each element from a normal distribution, rounded to an integer within the search space bounds.</summary>
/// <param name="Means">
/// The mean of the distribution before rounding, with one value for all elements or one for each.
/// </param>
/// <param name="Sigmas">
/// The standard deviation of the distribution before rounding, with one value for all elements or one for each. The
/// expected values are nonnegative and finite.
/// </param>
/// <remarks>
/// A negative deviation mirrors the noise, and an infinite one moves the element to the bound on the side of its normal
/// sample. A <c>NaN</c> mean or deviation gives zero, clamped to the bounds.
/// </remarks>
[Configuration("IntegerVector.NormalDistributedCreator")]
public record NormalDistributedCreator(RealVector Means, RealVector Sigmas)
    : SingleCandidateCreator<IntegerVector, IntegerVectorSearchSpace>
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
        if (context.SearchSpace is not IntegerVectorSearchSpace searchSpace)
            return;
        context.Require(Vector.AreBroadcastableTo(searchSpace.Length, Means), MeansParameter, $"must hold one value or the {searchSpace.Length} values of a candidate, but holds {Means.Count}");
        context.Require(Vector.AreBroadcastableTo(searchSpace.Length, Sigmas), SigmasParameter, $"must hold one value or the {searchSpace.Length} values of a candidate, but holds {Sigmas.Count}");
    }

    public override IntegerVector CreateCandidate(IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Create(random, searchSpace, Means, Sigmas);

    public static IntegerVector Create(IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace, RealVector means, RealVector sigmas) =>
        random.NextIntegerVectorNormal(searchSpace, means, sigmas);

    public static IntegerVector Create(
        IRandomNumberGenerator random, int length, IntegerVector minimum, IntegerVector maximum, RealVector means, RealVector sigmas)
    {
        IntegerVectorSearchSpace.ThrowIfInvalidBounds(length, minimum, maximum);
        return random.NextIntegerVectorNormal(minimum, maximum, means, sigmas, length);
    }
}
