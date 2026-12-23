namespace HEAL.HeuristicLib.Configuration;

/// <summary>Stores an <see cref="ObjectiveVector"/> as a sequence of real numbers, one for each objective.</summary>
/// <remarks>The catalog reports each value that is not a real number at its own index.</remarks>
[ConfigurationConverter]
public sealed class ObjectiveVectorConverter : IConfigurationValueConverter<ObjectiveVector>
{
    public ParameterShape Describe() => RealSequence.Shape;

    public ConfigurationValue Encode(ObjectiveVector value) => RealSequence.Encode(value);

    public ObjectiveVector Decode(ConfigurationValue value) => new(RealSequence.Decode(value));
}
