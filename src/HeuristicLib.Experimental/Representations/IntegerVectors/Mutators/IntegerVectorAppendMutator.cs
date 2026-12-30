using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>Extends a partly built vector by a uniform value within the bounds. A vector of full length has no move.</summary>
public record IntegerVectorAppendMutator : MoveMutator<IntegerVector, IntegerVectorSearchSpace, IntegerVectorAppendMove>
{
    public override bool TryDrawMove(
        IntegerVector current, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace, out IntegerVectorAppendMove move)
    {
        move = default;
        if (current.Count >= searchSpace.Length)
            return false;

        move = new IntegerVectorAppendMove(random.NextInt(
            searchSpace.GetMinimum(current.Count), searchSpace.GetMaximum(current.Count), inclusiveHigh: true));
        return true;
    }
}
