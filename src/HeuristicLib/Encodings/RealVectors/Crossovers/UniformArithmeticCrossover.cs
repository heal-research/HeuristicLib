using HEAL.HeuristicLib.Encodings.Vectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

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
    public double Alpha { get; init; } = 0.5;

    /// <summary>
    /// An integer is an exact count of positions to change, and a count above the vector length changes all of them. A
    /// fraction is a per-position probability, and <c>1.0</c> means all positions.
    /// </summary>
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
        return Cross(parent1, parent2, random, alpha, searchSpace.Minimum, searchSpace.Maximum, positions);
    }

    public static RealVector Cross(RealVector parent1, RealVector parent2, IRandomNumberGenerator random, double alpha, RealVector minimum, RealVector maximum,
        CountOrFraction positions)
    {
        var length = Vector.BroadcastLength(parent1, parent2);
        RealVectorOperatorValidation.Bounds(length, minimum, maximum);
        var selectedPositions = random.NextPositions(positions, length);
        var result = new double[length];
        for (var index = 0; index < result.Length; index++)
            result[index] = parent1[parent1.Count == 1 ? 0 : index];

        foreach (var index in selectedPositions)
        {
            var value1 = result[index];
            var value2 = parent2[parent2.Count == 1 ? 0 : index];
            var value = alpha * value1 + (1 - alpha) * value2;
            if (!double.IsFinite(value))
                value = ExtrapolateWithoutCancellation(value1, value2, alpha);
            result[index] = RealVector.ClampAt(value, minimum, maximum, index);
        }

        return RealVector.FromOwnedArray(result);
    }

    // Both weighted terms of a large extrapolation can overflow to opposite infinities. As a step away from the second
    // value, equal coordinates stay unchanged and an overflowing step saturates in its direction.
    private static double ExtrapolateWithoutCancellation(double value1, double value2, double alpha)
    {
        var difference = value1 - value2;
        var step = double.IsFinite(difference) ? alpha * difference : 2 * (alpha * ((value1 * 0.5) - (value2 * 0.5)));
        return value2 + step;
    }
}
