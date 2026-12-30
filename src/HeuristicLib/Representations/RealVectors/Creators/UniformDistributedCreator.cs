using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>Draws each element uniformly within the bounds.</summary>
[Configuration("RealVector.UniformDistributedCreator")]
public record UniformDistributedCreator : SingleCandidateCreator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    public UniformDistributedCreator() { }

    /// <summary>
    /// Pins the bounds to those of <paramref name="searchSpace"/> instead of taking them from the search space
    /// supplied at execution time.
    /// </summary>
    public UniformDistributedCreator(BoundedRealVectorSearchSpace searchSpace)
    {
        Minimum = searchSpace.Minimum;
        Maximum = searchSpace.Maximum;
    }

    /// <summary>
    /// Lower bounds overriding those of the search space supplied at execution time. Leave unset to use the search
    /// space bounds.
    /// </summary>
    /// <remarks>See <see cref="Ensures"/> for the bounds that keep candidates inside a given search space.</remarks>
    public RealVector? Minimum { get; init; }

    /// <summary>
    /// Upper bounds overriding those of the search space supplied at execution time. Leave unset to use the search
    /// space bounds.
    /// </summary>
    /// <remarks>See <see cref="Ensures"/> for the bounds that keep candidates inside a given search space.</remarks>
    public RealVector? Maximum { get; init; }

    public static Parameter<UniformDistributedCreator, RealVector?> MinimumParameter { get; } =
        new(nameof(Minimum), static creator => creator.Minimum, static (creator, value) => creator with { Minimum = value });

    public static Parameter<UniformDistributedCreator, RealVector?> MaximumParameter { get; } =
        new(nameof(Maximum), static creator => creator.Maximum, static (creator, value) => creator with { Maximum = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [MinimumParameter, MaximumParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <summary>
    /// Length comes from the search space. Bounds do too, unless both are overridden, in which case the override must
    /// lie inside the space's own bounds, which is reported when the configuration is validated.
    /// </summary>
    /// <remarks>
    /// A one sided override cannot be compared without knowing the space, so it is not checked here. Validation and
    /// creating a candidate reject effective bounds that are not finite, and an override outside the space's bounds.
    /// </remarks>
    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength => true,
        RealVectorBounds bounds when Minimum is not null && Maximum is not null => new RealVectorBounds(Minimum, Maximum).Implies(bounds),
        RealVectorBounds => true,
        _ => null
    };

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        if (context.SearchSpace is not BoundedRealVectorSearchSpace searchSpace)
            return;

        // Each override is reported on its own parameter, so one validation lists both.
        var minimumViolation = Minimum is null ? null : searchSpace.FindSamplingBoundViolation(Minimum, "minimum");
        var maximumViolation = Maximum is null ? null : searchSpace.FindSamplingBoundViolation(Maximum, "maximum");
        if (minimumViolation is not null)
            context.Require(false, MinimumParameter, minimumViolation);
        if (maximumViolation is not null)
            context.Require(false, MaximumParameter, maximumViolation);
        // What remains concerns both bounds together, or a bound the search space supplies.
        if (minimumViolation is null && maximumViolation is null && searchSpace.FindSamplingBoundsViolation(Minimum, Maximum) is (var message, _))
            context.Require(false, $"cannot sample the search space uniformly: {message}");
    }

    public override RealVector CreateCandidate(IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Create(random, searchSpace, Minimum, Maximum);

    public static RealVector Create(IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, RealVector? minimum = null, RealVector? maximum = null) =>
        random.NextRealVectorUniform(searchSpace, minimum, maximum);

    public static RealVector Create(IRandomNumberGenerator random, int length, RealVector minimum, RealVector maximum)
    {
        BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(length, minimum, maximum);
        return random.NextRealVectorUniform(minimum, maximum, length);
    }
}
