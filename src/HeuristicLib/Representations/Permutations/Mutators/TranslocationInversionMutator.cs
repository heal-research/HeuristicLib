using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Reverses an inclusive random segment and moves it to a sampled position in the remaining sequence, including its end.
/// Inputs shorter than two are returned unchanged.
/// </summary>
/// <remarks>
/// Described by Fogel (1993), Applying Evolutionary Programming to Selected Traveling
/// Salesman Problems, Cybernetics and Systems 24(1).
/// The moves are drawn and scored but not listed, because their number grows with the cube of the length.
/// </remarks>
[Configuration("Permutation.TranslocationInversionMutator")]
public record TranslocationInversionMutator : MoveMutator<Permutation, TranslocationMove>
{
    public override bool TryDrawMove(Permutation current, IRandomNumberGenerator random, out TranslocationMove move)
    {
        return TryDraw(current, random, out move);
    }

    private static bool TryDraw(Permutation current, IRandomNumberGenerator random, out TranslocationMove move)
    {
        var hasMove = TranslocationMutator.TryDraw(current, random, out move);
        move = move with { Inverted = true };
        return hasMove;
    }

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        return TryDraw(candidate, random, out var move) ? move.Apply(candidate) : candidate;
    }
}
