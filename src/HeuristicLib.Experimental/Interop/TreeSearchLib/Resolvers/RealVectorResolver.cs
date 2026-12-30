using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Interop.TreeSearchLib;

public readonly struct RealVectorResolver : IDecisionResolver<RealVector, double>
{
    public RealVector Resolve(IEnumerable<double> choices) => new(choices);
}
