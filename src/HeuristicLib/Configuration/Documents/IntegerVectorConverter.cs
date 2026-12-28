using HEAL.HeuristicLib.IntegerVectors;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Stores an <see cref="IntegerVector"/> as a sequence of integers.</summary>
[ConfigurationConverter]
public sealed class IntegerVectorConverter : IConfigurationValueConverter<IntegerVector>
{
    public ParameterShape Describe() => IntegerSequence.Shape;

    public ConfigurationValue Encode(IntegerVector value) => IntegerSequence.Encode(value);

    public IntegerVector Decode(ConfigurationValue value) => new(IntegerSequence.Decode(value));
}
