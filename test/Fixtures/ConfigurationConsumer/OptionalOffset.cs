using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>Reading metadata must leave the required label and the constructor's null default untouched.</summary>
[Configuration("Consumer.OptionalOffset")]
public sealed partial record OptionalOffset : IConfigurationNode<IAdaptation>
{
    public OptionalOffset(double? amount = null, OffsetUnit? unit = OffsetUnit.Absolute)
    {
        Amount = amount;
        Unit = unit;
    }

    [Parameter]
    public double? Amount { get; init; }

    [Parameter]
    public OffsetUnit? Unit { get; init; }

    [Parameter]
    public required string? Label { get; init; }

    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = Amount ?? 0 };
}

public enum OffsetUnit
{
    Relative,
    Absolute
}
