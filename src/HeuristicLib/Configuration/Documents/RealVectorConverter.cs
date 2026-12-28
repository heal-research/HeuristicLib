using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Stores a <see cref="RealVector"/> as a sequence of real numbers.</summary>
/// <remarks>The catalog reports each coordinate that is not a real number at its own index.</remarks>
[ConfigurationConverter]
public sealed class RealVectorConverter : IConfigurationValueConverter<RealVector>
{
    public ParameterShape Describe() => RealSequence.Shape;

    public ConfigurationValue Encode(RealVector value) => RealSequence.Encode(value);

    public RealVector Decode(ConfigurationValue value) => new(RealSequence.Decode(value));
}
