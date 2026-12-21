using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>A consumer's setting type that the library has no conversion for.</summary>
public readonly record struct Waypoint(double X, double Y);

/// <summary>Stores a waypoint as its two coordinates. Every catalog that discovers this assembly uses it.</summary>
[ConfigurationConverter]
public sealed class WaypointConverter : IConfigurationValueConverter<Waypoint>
{
    public ParameterShape Describe() => new ParameterShape.Sequence(new ParameterShape.Real());

    public ConfigurationValue Encode(Waypoint value) => new ConfigurationValue.Sequence([value.X, value.Y]);

    public Waypoint Decode(ConfigurationValue value) =>
        value is ConfigurationValue.Sequence { Items: { Count: 2 } items } && items[0] is ConfigurationValue.Real x &&
        items[1] is ConfigurationValue.Real y
            ? new Waypoint(x.Value, y.Value)
            : throw new InvalidOperationException("expected two coordinates.");
}

/// <summary>A consumer's adaptation with a setting that only a discovered converter makes portable.</summary>
[Configuration("Consumer.WaypointOffset")]
public sealed record WaypointOffset : IConfigurationNode<IAdaptation>
{
    public WaypointOffset(Waypoint target)
    {
        Target = target;
    }

    public Waypoint Target { get; init; }

    public static Parameter<WaypointOffset, Waypoint> TargetParameter { get; } =
        new(nameof(Target), static node => node.Target, static (node, value) => node with { Target = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [TargetParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;

    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = Target.X + Target.Y };
}
