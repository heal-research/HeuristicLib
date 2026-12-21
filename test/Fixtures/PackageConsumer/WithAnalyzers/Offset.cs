using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace PackageConsumer;

/// <summary>With the analyzers package, <c>[Parameter]</c> generates the declarations that CoreOnly writes by hand.</summary>
[Configuration("sample.offset")]
public sealed partial record Offset([property: Parameter] double Amount) : IConfigurationNode<IAdaptation>
{
    /// <inheritdoc/>
    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = Amount };
}
