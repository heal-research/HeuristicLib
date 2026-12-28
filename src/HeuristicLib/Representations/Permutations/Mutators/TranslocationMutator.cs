using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Moves an inclusive random segment to a sampled position in the remaining sequence, including its end.
/// Inputs shorter than two are returned unchanged.
/// </summary>
/// <remarks>
/// Described as displacement mutation by Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer.
/// The moves are drawn and scored but not listed, because their number grows with the cube of the length.
/// </remarks>
[Configuration("Permutation.TranslocationMutator")]
public record TranslocationMutator : MoveMutator<Permutation, TranslocationMove>
{
    public override bool TryDrawMove(Permutation current, IRandomNumberGenerator random, out TranslocationMove move)
    {
        return TryDraw(current, random, out move);
    }

    internal static bool TryDraw(Permutation current, IRandomNumberGenerator random, out TranslocationMove move)
    {
        move = default;
        if (current.Count < 2)
            return false;

        var (start, end) = random.NextSegment(current.Count);
        var remainder = current.Count - (end - start + 1);
        var destination = remainder == 0 ? 0 : random.NextInt(remainder + 1);
        move = new TranslocationMove(start, end, destination);
        return true;
    }

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        return TryDraw(candidate, random, out var move) ? move.Apply(candidate) : candidate;
    }
}
