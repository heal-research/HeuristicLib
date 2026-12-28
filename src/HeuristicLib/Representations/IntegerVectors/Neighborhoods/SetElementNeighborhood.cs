using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>Every vector in which one element has another value within the bounds.</summary>
/// <remarks>
/// Wide bounds make this neighborhood large, because every element takes every value.
/// <see cref="UniformMutator"/> with one position draws one of its neighbors, or the vector itself.
/// </remarks>
[Configuration("IntegerVector.SetElementNeighborhood")]
public sealed record SetElementNeighborhood : MoveNeighborhood<IntegerVector, IntegerVectorSearchSpace, SetElementMove>
{
    /// <summary>Returns every other value within the bounds for every element, by position and then by value.</summary>
    public override IEnumerable<SetElementMove> ListMoves(IntegerVector current, IntegerVectorSearchSpace searchSpace)
    {
        for (var position = 0; position < current.Count; position++)
        {
            // A long counts past the largest int, which can be the upper bound.
            for (long value = searchSpace.GetMinimum(position); value <= searchSpace.GetMaximum(position); value++)
            {
                if (value != current[position])
                    yield return new SetElementMove(position, (int)value);
            }
        }
    }
}
