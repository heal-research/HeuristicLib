using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Moves a uniformly chosen element to a uniformly chosen final position. Equal positions leave the candidate unchanged.
/// Candidates shorter than two elements are returned unchanged without drawing randomness.
/// </summary>
/// <remarks>
/// Described as insertion mutation by Fogel (1988), An Evolutionary Approach to the Traveling Salesman Problem,
/// Biological Cybernetics 60(2).
/// </remarks>
public record InsertionMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) => Mutate(parent, random);

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        if (candidate.Count < 2)
            return candidate;

        var source = random.NextInt(candidate.Count);
        var destination = random.NextInt(candidate.Count);
        if (source == destination)
            return candidate;

        var elements = candidate.ToArray();
        var moved = elements[source];
        if (source < destination)
            Array.Copy(elements, source + 1, elements, source, destination - source);
        else
            Array.Copy(elements, destination, elements, destination + 1, source - destination);
        elements[destination] = moved;
        return Permutation.FromOwnedArray(elements);
    }
}
