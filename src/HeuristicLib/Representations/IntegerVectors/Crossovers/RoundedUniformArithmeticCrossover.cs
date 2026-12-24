using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>
/// Computes a fixed weighted average of both parents at selected positions, then rounds and clamps it to the search space bounds.
/// Unselected positions keep the first parent's value.
/// </summary>
/// <remarks>
/// <para>
/// Described as arithmetic crossover by Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer. Applied at a fraction of the positions, it is described as continuous recombination by Dumitrescu,
/// Lazzerini, Jain and Dumitrescu (2000), Evolutionary Computation, CRC Press. With <c>Alpha = 0.5</c> at all positions
/// it is the intermediate recombination of two parents described by Beyer and Schwefel (2002), Evolution Strategies: A
/// Comprehensive Introduction, Natural Computing 1(1).
/// </para>
/// <para>
/// This variant rounds each value to an integer within the search space bounds.
/// </para>
/// </remarks>
[Configuration("IntegerVector.RoundedUniformArithmeticCrossover")]
public record RoundedUniformArithmeticCrossover : SingleCandidateCrossover<IntegerVector, IntegerVectorSearchSpace>
{
    /// <summary>
    /// Weight of the first parent. The second parent receives the complementary weight.
    /// A value outside <c>[0, 1]</c> extrapolates beyond the parents.
    /// </summary>
    /// <remarks>
    /// <c>NaN</c> keeps the first parent's value, and equal parents keep their value at any weight. Positive infinity
    /// extrapolates beyond the first parent and negative infinity beyond the second, up to the bound on that side.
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

    public static Parameter<RoundedUniformArithmeticCrossover, double> AlphaParameter { get; } =
        new(nameof(Alpha), static crossover => crossover.Alpha, static (crossover, value) => crossover with { Alpha = value });

    public static Parameter<RoundedUniformArithmeticCrossover, CountOrFraction> PositionsParameter { get; } =
        new(nameof(Positions), static crossover => crossover.Positions, static (crossover, value) => crossover with { Positions = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [AlphaParameter, PositionsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override IntegerVector CrossParents(Parents<IntegerVector> parents, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Cross(random, parents.Parent1, parents.Parent2, searchSpace, Alpha, Positions);

    public static IntegerVector Cross(IRandomNumberGenerator random, IntegerVector parent1, IntegerVector parent2, IntegerVectorSearchSpace searchSpace,
        double alpha, CountOrFraction positions)
    {
        return Cross(random, parent1, parent2, searchSpace.Minimum, searchSpace.Maximum, alpha, positions);
    }

    public static IntegerVector Cross(IRandomNumberGenerator random, IntegerVector parent1, IntegerVector parent2, IntegerVector minimum,
        IntegerVector maximum, double alpha, CountOrFraction positions)
    {
        if (parent1.Count != parent2.Count)
            throw new ArgumentException("Both parents must have the same length.", nameof(parent2));
        IntegerVectorSearchSpace.ThrowIfInvalidBounds(parent1.Count, minimum, maximum);
        int[] result = [.. parent1];
        foreach (var index in random.NextPositions(positions, result.Length))
        {
            var value = UniformArithmeticCrossover.WeightedAverage(parent1[index], parent2[index], alpha);
            result[index] = IntegerVector.RoundToInteger(value, minimum.BroadcastAt(index), maximum.BroadcastAt(index));
        }

        return IntegerVector.FromOwnedArray(result);
    }
}
