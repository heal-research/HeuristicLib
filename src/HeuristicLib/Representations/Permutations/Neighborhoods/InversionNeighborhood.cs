using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>Every permutation that differs by the reversal of one segment of at least two elements.</summary>
/// <remarks>
/// A permutation of n elements has n(n-1)/2 such neighbors. <see cref="InversionMutator"/> draws one of them. On a tour of a
/// symmetric traveling salesman problem the moves are the 2-opt moves of Croes (1958), A Method for Solving
/// Traveling-Salesman Problems, Operations Research 6(6).
/// </remarks>
[Configuration("Permutation.InversionNeighborhood")]
public sealed record InversionNeighborhood : MoveNeighborhood<Permutation, InversionMove>
{
    /// <summary>Returns the reversal of every segment of at least two elements, by start and then by end.</summary>
    public override IEnumerable<InversionMove> ListMoves(Permutation current)
    {
        for (var start = 0; start < current.Count - 1; start++)
        {
            for (var end = start + 1; end < current.Count; end++)
                yield return new InversionMove(start, end);
        }
    }
}
