using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.BoolVectors;

/// <summary>A partly built vector extended by either value. A vector of full length has no neighbors.</summary>
public sealed record BoolVectorAppendNeighborhood : MoveNeighborhood<BoolVector, BoolVectorSearchSpace, BoolVectorAppendMove>
{
    public override IEnumerable<BoolVectorAppendMove> ListMoves(BoolVector current, BoolVectorSearchSpace searchSpace)
    {
        return current.Count >= searchSpace.Length ? [] : [new(false), new(true)];
    }
}
