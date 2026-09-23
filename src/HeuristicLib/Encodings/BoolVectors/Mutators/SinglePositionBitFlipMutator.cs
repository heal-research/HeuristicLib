using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.BoolVectors;

/// <summary>
/// Flips exactly one uniformly chosen bit. Empty candidates are returned unchanged without drawing randomness.
/// </summary>
public record SinglePositionBitFlipMutator : SingleCandidateMutator<BoolVector>, IOperatorContract<BoolVector>
{
    public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => invariant switch
    {
        BoolVectorLength => true,
        BoolVectorCardinality => false,
        _ => null
    };

    public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random) => Mutate(parent, random);

    public static BoolVector Mutate(BoolVector candidate, IRandomNumberGenerator random)
    {
        if (candidate.Count == 0)
            return candidate;

        var elements = candidate.ToArray();
        var index = random.NextInt(elements.Length);
        elements[index] = !elements[index];
        return BoolVector.FromOwnedArray(elements);
    }
}
