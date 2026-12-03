using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Samples an interval extended by Alpha beyond the better parent and Beta beyond the worse parent, then clamps
/// to the search space bounds.
/// Both extension factors must be finite and nonnegative.
/// Parent1 must be the better parent. Use <see cref="OrderedParentPairsSelector{TCandidate}"/> to supply that order.
/// </summary>
/// <remarks>
/// Described as BLX-α-β by Herrera, Lozano and Sánchez (2003), A Taxonomy for the Crossover Operator for Real-Coded
/// Genetic Algorithms: An Experimental Study, International Journal of Intelligent Systems 18(3).
/// </remarks>
public record BlendAlphaBetaCrossover : SingleCandidateCrossover<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    public double Alpha { get; init; } = 0.75;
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

    protected override ICrossoverExecutor<RealVector> CreateExecutor<TRunSearchState>(
        ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, TRunSearchState> scope)
    {
        if (!double.IsFinite(Alpha) || Alpha < 0 || !double.IsFinite(Beta) || Beta < 0)
            throw new InvalidOperationException("Alpha and Beta must be finite and nonnegative.");
        return base.CreateExecutor(scope);
    }

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, searchSpace, Alpha, Beta);

    public static RealVector Cross(RealVector betterParent, RealVector worseParent, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, double alpha = 0.75, double beta = 0.25) =>
        Cross(betterParent, worseParent, random, searchSpace.Minimum, searchSpace.Maximum, alpha, beta);

    public static RealVector Cross(RealVector betterParent, RealVector worseParent, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, double alpha = 0.75, double beta = 0.25)
    {
        RealVectorOperatorValidation.Nonnegative(alpha, nameof(alpha));
        RealVectorOperatorValidation.Nonnegative(beta, nameof(beta));
        RealVectorOperatorValidation.FiniteBounds(betterParent.Count, minimum, maximum);
        var lower = new double[betterParent.Count];
        var upper = new double[betterParent.Count];
        for (var i = 0; i < lower.Length; i++)
        {
            var distance = Math.Abs(betterParent[i] - worseParent[i]);
            lower[i] = Math.Min(betterParent[i], worseParent[i]) - distance * (betterParent[i] <= worseParent[i] ? alpha : beta);
            upper[i] = Math.Max(betterParent[i], worseParent[i]) + distance * (betterParent[i] <= worseParent[i] ? beta : alpha);
            if (!double.IsFinite(lower[i]) || !double.IsFinite(upper[i]))
                throw new ArgumentException("The expanded parental interval must be finite.");
        }

        var result = new double[lower.Length];
        for (var i = 0; i < result.Length; i++)
        {
            var value = RealVectorOperatorValidation.Interpolate(lower[i], upper[i], random.NextDouble());
            result[i] = Math.Clamp(value, minimum[minimum.Count == 1 ? 0 : i], maximum[maximum.Count == 1 ? 0 : i]);
        }

        return RealVector.FromOwnedArray(result);
    }
}
