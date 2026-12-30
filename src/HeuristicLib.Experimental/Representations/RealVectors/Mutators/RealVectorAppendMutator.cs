using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>Extends a partly built vector by a uniform value within the bounds. A vector of full length has no move.</summary>
public record RealVectorAppendMutator : MoveMutator<RealVector, BoundedRealVectorSearchSpace, RealVectorAppendMove>
{
    public override bool TryDrawMove(
        RealVector current, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, out RealVectorAppendMove move)
    {
        move = default;
        if (current.Count >= searchSpace.Length)
            return false;

        move = new RealVectorAppendMove(random.NextDouble(searchSpace.GetMinimum(current.Count), searchSpace.GetMaximum(current.Count)));
        return true;
    }
}
