using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Moves a uniformly chosen element to a uniformly chosen final position. Equal positions leave the candidate unchanged.
/// Candidates shorter than two elements are returned unchanged without drawing randomness.
/// </summary>
/// <remarks>
/// Described as insertion mutation by Fogel (1988), An Evolutionary Approach to the Traveling Salesman Problem,
/// Biological Cybernetics 60(2).
/// </remarks>
[Configuration("Permutation.InsertionMutator")]
public record InsertionMutator : MoveMutator<Permutation, TranslocationMove>
{
    public override bool TryDrawMove(Permutation current, IRandomNumberGenerator random, out TranslocationMove move)
    {
        return TryDraw(current, random, out move);
    }

    private static bool TryDraw(Permutation current, IRandomNumberGenerator random, out TranslocationMove move)
    {
        move = default;
        if (current.Count < 2)
            return false;

        var source = random.NextInt(current.Count);
        var destination = random.NextInt(current.Count);
        move = new TranslocationMove(source, source, destination);
        return true;
    }

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        return TryDraw(candidate, random, out var move) ? move.Apply(candidate) : candidate;
    }
}
