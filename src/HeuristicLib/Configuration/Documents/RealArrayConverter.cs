namespace HEAL.HeuristicLib.Configuration;

/// <summary>Stores a list of real numbers, such as the weights of a choice, as a sequence.</summary>
/// <remarks>The catalog reports each item that is not a real number at its own index.</remarks>
[ConfigurationConverter]
public sealed class RealArrayConverter : IConfigurationValueConverter<ValueArray<double>>
{
    public ParameterShape Describe() => RealSequence.Shape;

    public ConfigurationValue Encode(ValueArray<double> value) => RealSequence.Encode(value);

    public ValueArray<double> Decode(ConfigurationValue value) => [.. RealSequence.Decode(value)];
}
