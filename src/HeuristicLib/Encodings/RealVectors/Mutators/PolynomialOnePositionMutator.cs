using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Applies the HeuristicLab polynomial displacement to one randomly chosen coordinate, then clamps to bounds.
/// Contiguity controls concentration around zero. MaximumManipulation bounds the absolute displacement.
/// Both settings must be finite and nonnegative.
/// </summary>
public record PolynomialOnePositionMutator : SingleCandidateMutator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    public double Contiguity { get; init; } = 20;
    public double MaximumManipulation { get; init; } = 1;

    public static Parameter<PolynomialOnePositionMutator, double> ContiguityParameter { get; } =
        new(nameof(Contiguity), static configuration => configuration.Contiguity, static (configuration, value) => configuration with { Contiguity = value });

    public static Parameter<PolynomialOnePositionMutator, double> MaximumManipulationParameter { get; } =
        new(nameof(MaximumManipulation), static configuration => configuration.MaximumManipulation, static (configuration, value) => configuration with { MaximumManipulation = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [ContiguityParameter, MaximumManipulationParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public ValueArray<ICandidateInvariant<RealVector>> Requires => [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    protected override IMutationExecutor<RealVector> CreateExecutor<TRunSearchState>(
        ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, TRunSearchState> scope)
    {
        if (!double.IsFinite(Contiguity) || Contiguity < 0 || !double.IsFinite(MaximumManipulation) || MaximumManipulation < 0)
            throw new InvalidOperationException("Contiguity and MaximumManipulation must be finite and nonnegative.");
        return base.CreateExecutor(scope);
    }

    public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Mutate(parent, random, searchSpace, Contiguity, MaximumManipulation);

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, double contiguity = 20, double maximumManipulation = 1) =>
        Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum, contiguity, maximumManipulation);

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, double contiguity = 20, double maximumManipulation = 1) =>
        PolynomialDisplacementMutation.Mutate(candidate, random, minimum, maximum, contiguity, maximumManipulation, false);
}
