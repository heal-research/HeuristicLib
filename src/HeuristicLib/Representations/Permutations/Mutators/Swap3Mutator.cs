using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Rotates three distinct sampled positions. Sampling uses three bounded draws without rejection.
/// Inputs shorter than three are returned unchanged.
/// </summary>
/// <remarks>
/// The moves are drawn and scored but not listed, because their number grows with the cube of the length.
/// </remarks>
[Configuration("Permutation.Swap3Mutator")]
public record Swap3Mutator : MoveMutator<Permutation, Swap3Move>
{
    public override bool TryDrawMove(Permutation current, IRandomNumberGenerator random, out Swap3Move move)
    {
        return TryDraw(current, random, out move);
    }

    private static bool TryDraw(Permutation current, IRandomNumberGenerator random, out Swap3Move move)
    {
        move = default;
        if (current.Count < 3)
            return false;

        var (first, second) = random.NextDistinctPair(current.Count);
        var third = random.NextInt(current.Count - 2);
        if (third >= Math.Min(first, second))
            third++;
        if (third >= Math.Max(first, second))
            third++;
        move = new Swap3Move(first, second, third);
        return true;
    }

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        return TryDraw(candidate, random, out var move) ? move.Apply(candidate) : candidate;
    }
}
