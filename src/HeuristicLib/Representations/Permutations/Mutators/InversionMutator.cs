using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Reverses the segment between two distinct positions drawn uniformly over all pairs. Inputs shorter than two are
/// returned unchanged.
/// </summary>
/// <remarks>
/// Described as inversion mutation by Eiben and Smith (2003), Introduction to Evolutionary Computing, Springer.
/// </remarks>
[Configuration("Permutation.InversionMutator")]
public record InversionMutator : MoveMutator<Permutation, InversionMove>
{
    public override bool TryDrawMove(Permutation current, IRandomNumberGenerator random, out InversionMove move)
    {
        return TryDraw(current, random, out move);
    }

    private static bool TryDraw(Permutation current, IRandomNumberGenerator random, out InversionMove move)
    {
        move = default;
        if (current.Count < 2)
            return false;

        var (start, end) = random.NextSegment(current.Count);
        move = new InversionMove(start, end);
        return true;
    }

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        return TryDraw(candidate, random, out var move) ? move.Apply(candidate) : candidate;
    }
}
