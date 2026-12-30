using HEAL.HeuristicLib.IntegerVectors;

namespace HEAL.HeuristicLib.Interop.TreeSearchLib;

public readonly struct IntegerVectorResolver : IDecisionResolver<IntegerVector, int>
{
    public IntegerVector Resolve(IEnumerable<int> choices) => new(choices);
}
