using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>A partly built vector extended by every value within the bounds. A vector of full length has no neighbors.</summary>
public sealed record IntegerVectorAppendNeighborhood : MoveNeighborhood<IntegerVector, IntegerVectorSearchSpace, IntegerVectorAppendMove>
{
    /// <summary>Returns every value within the bounds for the next element in ascending order.</summary>
    public override IEnumerable<IntegerVectorAppendMove> ListMoves(IntegerVector current, IntegerVectorSearchSpace searchSpace)
    {
        if (current.Count >= searchSpace.Length)
            yield break;

        // A long counts past the largest int, which can be the upper bound.
        long maximum = searchSpace.GetMaximum(current.Count);
        for (long value = searchSpace.GetMinimum(current.Count); value <= maximum; value++)
            yield return new IntegerVectorAppendMove((int)value);
    }
}
