using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.BoolVectors;

/// <summary>Every vector in which one set element is cleared and one cleared element is set.</summary>
/// <remarks>
/// A vector with k of n elements set has k(n-k) such neighbors, and each has k elements set again.
/// <see cref="BitSwapMutator"/> draws one of them.
/// </remarks>
[Configuration("BoolVector.BitSwapNeighborhood")]
public sealed record BitSwapNeighborhood
    : MoveNeighborhood<BoolVector, FixedCardinalityBoolVectorSearchSpace, BitSwapMove>, IOperatorContract<BoolVector>
{
    /// <summary>
    /// Returns every pair of a set and a cleared element. For a candidate off the search space's cardinality it returns
    /// the single changes that move it there.
    /// </summary>
    public override IEnumerable<BitSwapMove> ListMoves(BoolVector current, FixedCardinalityBoolVectorSearchSpace searchSpace)
    {
        var setCount = FixedCardinalityBoolVectorSearchSpace.CountSetElements(current);
        int?[] toClear = setCount >= searchSpace.Cardinality ? PositionsOf(current, value: true) : [null];
        int?[] toSet = setCount <= searchSpace.Cardinality ? PositionsOf(current, value: false) : [null];
        return toClear.SelectMany(cleared => toSet.Select(set => new BitSwapMove(cleared, set)));
    }

    /// <summary>
    /// A swap keeps the length, and a candidate that already has the search space's cardinality keeps that too.
    /// </summary>
    public bool? Ensures(ICandidateInvariant<BoolVector> invariant)
    {
        return invariant switch
        {
            BoolVectorLength or BoolVectorCardinality => true,
            _ => null
        };
    }

    private static int?[] PositionsOf(BoolVector candidate, bool value)
    {
        return [.. Enumerable.Range(0, candidate.Count).Where(position => candidate[position] == value)];
    }
}
