using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.BoolVectors;

/// <summary>Every vector that differs in one element.</summary>
/// <remarks>
/// A vector has as many such neighbors as elements. <see cref="BitFlipMutator"/> with one position draws one of them. A flip
/// changes the number of set elements, so use <see cref="BitSwapNeighborhood"/> where the count has to survive.
/// </remarks>
[Configuration("BoolVector.BitFlipNeighborhood")]
public sealed record BitFlipNeighborhood : MoveNeighborhood<BoolVector, BoolVectorSearchSpace, BitFlipMove>, IOperatorContract<BoolVector>
{
    /// <summary>Returns the flip of every single element, in order.</summary>
    public override IEnumerable<BitFlipMove> ListMoves(BoolVector current, BoolVectorSearchSpace searchSpace)
    {
        return Enumerable.Range(0, current.Count).Select(static position => new BitFlipMove(position));
    }

    /// <summary>A flip keeps the length and changes the number of set elements.</summary>
    public bool? Ensures(ICandidateInvariant<BoolVector> invariant)
    {
        return invariant switch
        {
            BoolVectorLength => true,
            BoolVectorCardinality => false,
            _ => null
        };
    }
}
