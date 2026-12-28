using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.BoolVectors;

/// <summary>Extends a partly built vector by a random element. A vector of full length has no move.</summary>
public record BoolVectorAppendMutator : MoveMutator<BoolVector, BoolVectorSearchSpace, BoolVectorAppendMove>
{
    public override bool TryDrawMove(
        BoolVector current, IRandomNumberGenerator random, BoolVectorSearchSpace searchSpace, out BoolVectorAppendMove move)
    {
        var hasMove = current.Count < searchSpace.Length;
        move = hasMove ? new(random.NextBool()) : default;
        return hasMove;
    }
}
