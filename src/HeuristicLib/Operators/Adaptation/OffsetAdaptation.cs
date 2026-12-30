using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Links configured base values to one runtime offset adaptation.</summary>
[Configuration("OffsetAdaptation")]
public sealed class OffsetAdaptation : Adaptation<AdaptedOffset>
{
    public override AdaptedOffset CreateExecutionNode(ResolutionScope scope) => new();
}
