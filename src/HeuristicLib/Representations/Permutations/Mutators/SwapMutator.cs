using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Swaps the values at two distinct positions drawn uniformly over all pairs. Inputs shorter than two are returned
/// unchanged.
/// </summary>
/// <remarks>
/// Described as swap mutation by Eiben and Smith (2003), Introduction to Evolutionary Computing, Springer.
/// </remarks>
[Configuration("Permutation.SwapMutator")]
public record SwapMutator : MoveMutator<Permutation, SwapMove>
{
    public override bool TryDrawMove(Permutation current, IRandomNumberGenerator random, out SwapMove move)
    {
        return TryDraw(current, random, out move);
    }

    private static bool TryDraw(Permutation current, IRandomNumberGenerator random, out SwapMove move)
    {
        move = default;
        if (current.Count < 2)
            return false;

        var (first, second) = random.NextDistinctPair(current.Count);
        // The same swap is the same move, as the neighborhood lists it, whichever position is drawn first.
        move = new SwapMove(Math.Min(first, second), Math.Max(first, second));
        return true;
    }

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        return TryDraw(candidate, random, out var move) ? move.Apply(candidate) : candidate;
    }
}
