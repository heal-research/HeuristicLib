using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.BoolVectors;

/// <summary>
/// Flips selected bits, which can change the number of set elements and so suits
/// <see cref="BoolVectorSearchSpace"/> rather than <see cref="FixedCardinalityBoolVectorSearchSpace"/>. Use
/// <see cref="BitSwapMutator"/> where the count has to survive.
/// </summary>
/// <remarks>
/// Described as bit-flipping mutation by Eiben and Smith (2003), Introduction to Evolutionary Computing, Springer.
/// Flipping exactly one position follows Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer.
/// </remarks>
public record BitFlipMutator : SingleCandidateMutator<BoolVector, BoolVectorSearchSpace>, IOperatorContract<BoolVector>
{
    /// <summary>
    /// An integer is an exact count of positions to change, and a count above the vector length changes all of them. A
    /// fraction is a per-position probability, and <c>1.0</c> means all positions.
    /// <see langword="null"/> uses the per-position probability <c>1 / length</c>.
    /// </summary>
    public CountOrFraction? Positions { get; init; }

    public static Parameter<BitFlipMutator, CountOrFraction?> PositionsParameter { get; } =
        new(nameof(Positions), static mutator => mutator.Positions, static (mutator, value) => mutator with { Positions = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PositionsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <remarks>
    /// Length survives a flip and cardinality does not, so this operator is refused over a search space that
    /// constrains the count rather than failing once the run is under way.
    /// </remarks>
    public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => invariant switch
    {
        BoolVectorLength => true,
        BoolVectorCardinality => false,
        _ => null
    };

    public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random, BoolVectorSearchSpace searchSpace) =>
        Mutate(parent, random, Positions);

    public static BoolVector Mutate(BoolVector candidate, IRandomNumberGenerator random, CountOrFraction? positions = null)
    {
        var length = candidate.Count;
        var selectedPositions = random.NextPositions(positions ?? CountOrFraction.FromFraction(1.0 / length), length);
        var elements = candidate.ToArray();
        foreach (var index in selectedPositions)
            elements[index] = !elements[index];

        return length == 0 ? candidate : BoolVector.FromOwnedArray(elements);
    }
}
