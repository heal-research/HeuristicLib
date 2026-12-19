using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>Supports parameter paths without opting into discovery or persistence.</summary>
public sealed partial record LocalOffset([property: Parameter] double Offset) : IConfigurationNode<IAdaptation>
{
    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = Offset };
}
