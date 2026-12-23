using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Links configured base values to one runtime scale adaptation.</summary>
[Configuration("ScaleAdaptation")]
public sealed class ScaleAdaptation : Adaptation<AdaptedScale>
{
    public override AdaptedScale CreateExecutionNode(ResolutionScope scope) => new();
}
