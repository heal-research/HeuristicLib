using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Stores a <see cref="RealVector"/> as a sequence of real numbers.</summary>
/// <remarks>An integer coordinate is accepted when a <see cref="double"/> represents it exactly. The catalog reports each
/// coordinate that is not a real number at its own index.</remarks>
[ConfigurationConverter]
public sealed class RealVectorConverter : IConfigurationValueConverter<RealVector>
{
    public ParameterShape Describe() => new ParameterShape.Sequence(new ParameterShape.Real());

    public ConfigurationValue Encode(RealVector value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new ConfigurationValue.Sequence([.. value.Select(coordinate => (ConfigurationValue)coordinate)]);
    }

    public RealVector Decode(ConfigurationValue value)
    {
        if (value is not ConfigurationValue.Sequence sequence)
            throw new InvalidOperationException("expected a sequence of real numbers.");
        var coordinates = new double[sequence.Items.Count];
        for (var i = 0; i < coordinates.Length; i++)
        {
            if (!ConfigurationSettings.TryReal(sequence.Items[i], out coordinates[i]))
                throw new InvalidOperationException($"item {i} is not a real number.");
        }
        return new RealVector(coordinates);
    }
}
