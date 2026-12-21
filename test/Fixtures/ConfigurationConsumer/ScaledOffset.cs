using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>A consumer's strategy that a type argument selects.</summary>
public interface IScaling
{
    static abstract double Apply(double value);
}

/// <summary>Leaves the value unchanged.</summary>
[ConfigurationOption("Identity")]
public readonly struct IdentityScaling : IScaling
{
    public static double Apply(double value) => value;
}

/// <summary>Doubles the value.</summary>
[ConfigurationOption("Doubled")]
public readonly struct DoubledScaling : IScaling
{
    public static double Apply(double value) => 2 * value;
}

/// <summary>A consumer's adaptation whose scaling a document selects by name.</summary>
[Configuration("Consumer.ScaledOffset")]
public sealed partial record ScaledOffset<[ConfigurationChoice("Scaling")] TScaling> : IConfigurationNode<IAdaptation>
    where TScaling : IScaling
{
    public ScaledOffset(double offset)
    {
        Offset = offset;
    }

    [Parameter]
    public double Offset { get; init; }

    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = TScaling.Apply(Offset) };
}
