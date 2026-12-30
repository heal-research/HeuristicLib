using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>
/// Replaces the selected positions with values drawn uniformly within the search space bounds. A drawn value may equal
/// the original.
/// </summary>
/// <remarks>
/// Described as uniform mutation by Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer.
/// <para>
/// With <see cref="Positions"/> set to the count 1, the default, the mutator changes a vector by one
/// <see cref="SetElementMove"/>, which a problem can score.
/// </para>
/// </remarks>
[Configuration("IntegerVector.UniformMutator")]
public record UniformMutator
    : MoveMutator<IntegerVector, IntegerVectorSearchSpace, SetElementMove>
{
    /// <summary>
    /// The positions to change. An integer is an exact count, which is expected to be nonnegative. A fraction is a
    /// per-position probability, expected in <c>[0, 1]</c>, and <c>1.0</c> means all positions.
    /// </summary>
    /// <remarks>
    /// A negative count and a probability at most zero or <c>NaN</c> change nothing. A count above the vector length and
    /// a probability above one change every position.
    /// </remarks>
    public CountOrFraction Positions { get; init; } = 1;

    public static Parameter<UniformMutator, CountOrFraction> PositionsParameter { get; } =
        new(nameof(Positions), static mutator => mutator.Positions, static (mutator, value) => mutator with { Positions = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PositionsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override bool UsesMoves => Positions.Count == 1;

    public override bool TryDrawMove(
        IntegerVector current, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace, out SetElementMove move)
    {
        move = default;
        IntegerVectorSearchSpace.ThrowIfInvalidBounds(current.Count, searchSpace.Minimum, searchSpace.Maximum);
        if (current.Count == 0)
            return false;

        var position = random.NextPositions(1, current.Count).Single();
        move = new SetElementMove(position, random.NextIntegerVectorUniformAt(searchSpace.Minimum, searchSpace.Maximum, position));
        return true;
    }

    protected override IntegerVector MutateWithoutMove(
        IntegerVector parent, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace)
    {
        return Mutate(parent, random, searchSpace, Positions);
    }

    public static IntegerVector Mutate(IntegerVector candidate, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace, CountOrFraction positions) =>
        Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum, positions);

    public static IntegerVector Mutate(IntegerVector candidate, IRandomNumberGenerator random, IntegerVector minimum, IntegerVector maximum, CountOrFraction positions)
    {
        IntegerVectorSearchSpace.ThrowIfInvalidBounds(candidate.Count, minimum, maximum);
        int[] result = [.. candidate];
        foreach (var index in random.NextPositions(positions, candidate.Count))
        {
            result[index] = random.NextIntegerVectorUniformAt(minimum, maximum, index);
        }

        return candidate.Count == 0 ? candidate : IntegerVector.FromOwnedArray(result);
    }
}
