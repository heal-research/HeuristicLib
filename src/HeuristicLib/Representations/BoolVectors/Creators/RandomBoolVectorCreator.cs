using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.BoolVectors;

/// <summary>
/// Draws each element independently, so the candidate has the search space's length and no other structure.
/// </summary>
/// <remarks>
/// Independent draws reach a given number of set elements only by chance. The library has no creator that draws members
/// of <see cref="FixedCardinalityBoolVectorSearchSpace"/>.
/// </remarks>
[Configuration("BoolVector.RandomBoolVectorCreator")]
public record RandomBoolVectorCreator : SingleCandidateCreator<BoolVector, BoolVectorSearchSpace>, IOperatorContract<BoolVector>
{
    /// <summary>
    /// Gets the probability that an element is set. The expected value is in <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>A probability at most zero or <c>NaN</c> sets no element, and one at least one sets every element.</remarks>
    public double SetProbability { get; init; } = 0.5;

    public static Parameter<RandomBoolVectorCreator, double> SetProbabilityParameter { get; } =
        new(nameof(SetProbability), static creator => creator.SetProbability, static (creator, value) => creator with { SetProbability = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [SetProbabilityParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => invariant switch
    {
        BoolVectorLength length => length.Length >= 0,
        _ => null
    };

    public override BoolVector CreateCandidate(IRandomNumberGenerator random, BoolVectorSearchSpace searchSpace) =>
        Create(random, searchSpace.Length, SetProbability);

    public static BoolVector Create(IRandomNumberGenerator random, BoolVectorSearchSpace searchSpace) =>
        Create(random, searchSpace.Length, setProbability: 0.5);

    public static BoolVector Create(IRandomNumberGenerator random, int length, double setProbability = 0.5) =>
        BoolVector.FromOwnedArray(random.NextBools(length, setProbability));
}
