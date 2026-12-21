using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Configuration.Declarations;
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

    public Waypoint Decode(ConfigurationValue value)
    {
        return value is ConfigurationValue.Sequence { Items: { Count: 2 } items }
            ? new Waypoint(Coordinate(items[0]), Coordinate(items[1]))
            : throw new InvalidOperationException("expected two coordinates.");
    }

    private static double Coordinate(ConfigurationValue value)
    {
        if (value is ConfigurationValue.Real real)
            return real.Value;
        if (value is ConfigurationValue.Integer integer)
        {
            var number = double.CreateTruncating(integer.Value);
            if (double.IsFinite(number) && new System.Numerics.BigInteger(number) == integer.Value)
                return number;
        }
        throw new InvalidOperationException("expected a real coordinate.");
    }
}

/// <summary>A consumer's adaptation with a setting that only a discovered converter makes portable.</summary>
/// <remarks>The generator declares the waypoint a setting without knowing the converter, which the catalog finds.</remarks>
[Configuration("Consumer.WaypointOffset")]
public sealed partial record WaypointOffset : IConfigurationNode<IAdaptation>
{
    public WaypointOffset(Waypoint target)
    {
        Target = target;
    }

    [Parameter]
    public Waypoint Target { get; init; }

    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = Target.X + Target.Y };
}
