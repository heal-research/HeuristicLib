using HEAL.HeuristicLib.Encodings.Vectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.IntegerVectors;

/// <summary>
/// Replaces the selected positions with values drawn uniformly within the search space bounds. A drawn value may equal
/// the original.
/// </summary>
/// <remarks>
/// Described as uniform mutation by Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer.
/// </remarks>
public record UniformMutator
    : SingleCandidateMutator<IntegerVector, IntegerVectorSearchSpace>
{
    /// <summary>
    /// An integer is an exact count of positions to change, and a count above the vector length changes all of them. A
    /// fraction is a per-position probability, and <c>1.0</c> means all positions.
    /// </summary>
    public CountOrFraction Positions { get; init; } = 1;

    public static Parameter<UniformMutator, CountOrFraction> PositionsParameter { get; } =
        new(nameof(Positions), static mutator => mutator.Positions, static (mutator, value) => mutator with { Positions = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PositionsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override IntegerVector MutateCandidate(IntegerVector parent, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Mutate(parent, random, searchSpace, Positions);

    public static IntegerVector Mutate(IntegerVector candidate, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace, CountOrFraction positions) =>
        Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum, positions);

    public static IntegerVector Mutate(IntegerVector candidate, IRandomNumberGenerator random, IntegerVector minimum, IntegerVector maximum, CountOrFraction positions)
    {
        if (!Vector.AreBroadcastableTo(candidate.Count, minimum, maximum))
            throw new ArgumentException("Minimum and maximum must each have length 1 or match the candidate length.");

        IntegerVectorSearchSpace.ThrowIfInvalidBounds(candidate.Count, minimum, maximum);
        var result = candidate.ToArray();
        foreach (var index in random.NextPositions(positions, candidate.Count))
        {
            result[index] = random.NextIntegerVectorUniformAt(minimum, maximum, index);
        }

        return candidate.Count == 0 ? candidate : IntegerVector.FromOwnedArray(result);
    }
}
