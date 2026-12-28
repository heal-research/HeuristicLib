using HEAL.HeuristicLib.BoolVectors;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Stores a <see cref="BoolVector"/> as a sequence of Boolean values.</summary>
[ConfigurationConverter]
public sealed class BoolVectorConverter : IConfigurationValueConverter<BoolVector>
{
    public ParameterShape Describe() => new ParameterShape.Sequence(new ParameterShape.Boolean());

    public ConfigurationValue Encode(BoolVector value)
    {
        return new ConfigurationValue.Sequence([.. value.Select(bit => (ConfigurationValue)bit)]);
    }

    public BoolVector Decode(ConfigurationValue value)
    {
        if (value is not ConfigurationValue.Sequence sequence)
            throw new InvalidOperationException("expected a sequence of Boolean values.");
        return new(sequence.Items.Select((item, index) => item is ConfigurationValue.Boolean bit
            ? bit.Value
            : throw new InvalidOperationException($"item {index} is not a Boolean value.")));
    }
}
