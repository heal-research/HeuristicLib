using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Computes a fixed weighted average of both parents at selected positions and clamps it to the search space bounds.
/// Unselected positions keep the first parent's value.
/// </summary>
/// <remarks>
/// Described as arithmetic crossover by Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer. Applied at a fraction of the positions, it is described as continuous recombination by Dumitrescu,
/// Lazzerini, Jain and Dumitrescu (2000), Evolutionary Computation, CRC Press. With <c>Alpha = 0.5</c> at all positions
/// it is the intermediate recombination of two parents described by Beyer and Schwefel (2002), Evolution Strategies: A
/// Comprehensive Introduction, Natural Computing 1(1).
/// </remarks>
[Configuration("RealVector.UniformArithmeticCrossover")]
public record UniformArithmeticCrossover : SingleCandidateCrossover<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    /// <summary>
    /// Weight of the first parent. The second parent receives the complementary weight.
    /// A value outside <c>[0, 1]</c> extrapolates beyond the parents.
    /// </summary>
    /// <remarks>
    /// <c>NaN</c> keeps the first parent's value, and equal parents keep their value at any weight. Positive infinity
    /// extrapolates beyond the first parent and negative infinity beyond the second, up to the bound on that side. Parents
    /// at opposite infinities have no average and keep the first parent's value.
    /// </remarks>
    public double Alpha { get; init; } = 0.5;

    /// <summary>
    /// The positions to change. An integer is an exact count, which is expected to be nonnegative. A fraction is a
    /// per-position probability, expected in <c>[0, 1]</c>, and <c>1.0</c> means all positions.
    /// </summary>
    /// <remarks>
    /// A negative count and a probability at most zero or <c>NaN</c> change nothing. A count above the vector length and
    /// a probability above one change every position.
    /// </remarks>
    public CountOrFraction Positions { get; init; } = 1.0;

    public static Parameter<UniformArithmeticCrossover, double> AlphaParameter { get; } =
        new(nameof(Alpha), static crossover => crossover.Alpha, static (crossover, value) => crossover with { Alpha = value });

    public static Parameter<UniformArithmeticCrossover, CountOrFraction> PositionsParameter { get; } =
        new(nameof(Positions), static crossover => crossover.Positions, static (crossover, value) => crossover with { Positions = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [AlphaParameter, PositionsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, searchSpace, Alpha, Positions);

    public static RealVector Cross(RealVector parent1, RealVector parent2, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace,
        double alpha, CountOrFraction positions)
    {
        return CrossWithinBounds(parent1, parent2, random, searchSpace.Minimum, searchSpace.Maximum, alpha, positions);
    }

    public static RealVector CrossWithinBounds(
        RealVector parent1, RealVector parent2, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, double alpha,
        CountOrFraction positions)
    {
        var length = Vector.BroadcastLength(parent1, parent2);
        BoundedRealVectorSearchSpace.ThrowIfInvalidBounds(length, minimum, maximum);
        var selectedPositions = random.NextPositions(positions, length);
        var result = new double[length];
        for (var index = 0; index < result.Length; index++)
            result[index] = parent1.BroadcastAt(index);

        foreach (var index in selectedPositions)
        {
            var value1 = result[index];
            var value2 = parent2.BroadcastAt(index);
            result[index] = RealVector.ClampAt(WeightedAverage(value1, value2, alpha), minimum, maximum, index);
        }

        return RealVector.FromOwnedArray(result);
    }

    /// <summary>
    /// Computes the average of two values with weight <paramref name="alpha"/> on the first and the complementary weight
    /// on the second.
    /// </summary>
    /// <remarks>
    /// A weight outside <c>[0, 1]</c> extrapolates and keeps equal values, and <c>NaN</c> keeps the first value. A zero
    /// weight or a zero value adds nothing, also beside an infinity. An infinite value follows IEEE arithmetic, and
    /// opposite infinite values, which have no average, keep the first value.
    /// </remarks>
    public static double WeightedAverage(double value1, double value2, double alpha)
    {
        // A huge weight must not cancel equal values to zero. A weight in [0, 1] runs the ordinary formula, whose rounding
        // stays within an ulp.
#pragma warning disable S1244 // exact comparison is the intended semantics here
        if (double.IsNaN(alpha) || (value1 == value2 && alpha is < 0 or > 1))
            return value1;
#pragma warning restore S1244

        var value = WeightedTerm(alpha, value1) + WeightedTerm(1 - alpha, value2);
        if (double.IsFinite(value))
            return value;

        if (!double.IsFinite(value1) || !double.IsFinite(value2))
            return double.IsNaN(value) ? value1 : value;

        // The weighted terms of finite values overflowed, possibly to opposite infinities, so the result is taken as a step
        // away from the second value. An overflowing step saturates in its direction.
        var difference = value1 - value2;
        var step = double.IsFinite(difference) ? alpha * difference : 2 * (alpha * ((value1 * 0.5) - (value2 * 0.5)));
        return value2 + step;
    }

    private static double WeightedTerm(double weight, double value)
    {
        return weight == 0 || value == 0 ? 0 : weight * value;
    }
}
