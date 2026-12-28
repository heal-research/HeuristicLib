using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>Every permutation in which one element has moved to another position.</summary>
/// <remarks>A permutation of n elements has (n-1)² such neighbors. <see cref="InsertionMutator"/> draws one of them.</remarks>
[Configuration("Permutation.InsertionNeighborhood")]
public sealed record InsertionNeighborhood : MoveNeighborhood<Permutation, TranslocationMove>
{
    /// <summary>
    /// Returns the insertion of every element at every other position, by the element's position and then by its new one.
    /// </summary>
    /// <remarks>
    /// Moving an element to the next position and moving the next element back give the same neighbor, so only the first
    /// of the two is listed.
    /// </remarks>
    public override IEnumerable<TranslocationMove> ListMoves(Permutation current)
    {
        for (var source = 0; source < current.Count; source++)
        {
            for (var destination = 0; destination < current.Count; destination++)
            {
                if (destination != source && destination != source - 1)
                    yield return new TranslocationMove(source, source, destination);
            }
        }
    }
}
