using HEAL.HeuristicLib.BoolVectors;

namespace HEAL.HeuristicLib.Interop.TreeSearchLib;

public readonly struct BoolVectorResolver : IDecisionResolver<BoolVector, bool>
{
    public BoolVector Resolve(IEnumerable<bool> choices) => new(choices);
}
