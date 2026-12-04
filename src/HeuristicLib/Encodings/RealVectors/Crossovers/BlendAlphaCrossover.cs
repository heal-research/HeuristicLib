using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Samples the parental interval expanded by Alpha at both ends, then clamps to the search space bounds.
/// Alpha must be finite and nonnegative.
/// </summary>
/// <remarks>
/// Described as BLX-α by Eshelman and Schaffer (1993), Real-Coded Genetic Algorithms and Interval-Schemata, Foundations
/// of Genetic Algorithms 2.
/// </remarks>
public record BlendAlphaCrossover : SingleCandidateCrossover<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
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

    protected override ICrossoverExecutor<RealVector> CreateExecutor<TRunSearchState>(
        ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, TRunSearchState> scope)
    {
        if (!double.IsFinite(Alpha) || Alpha < 0)
            throw new InvalidOperationException("Alpha must be finite and nonnegative.");
        return base.CreateExecutor(scope);
    }

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, searchSpace, Alpha);

    public static RealVector Cross(RealVector parent1, RealVector parent2, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, double alpha = 0.5) =>
        Cross(parent1, parent2, random, searchSpace.Minimum, searchSpace.Maximum, alpha);

    public static RealVector Cross(RealVector parent1, RealVector parent2, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, double alpha = 0.5) =>
        BlendAlphaBetaCrossover.Cross(parent1, parent2, random, minimum, maximum, alpha, alpha);
}
