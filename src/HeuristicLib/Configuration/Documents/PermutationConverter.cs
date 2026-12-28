using HEAL.HeuristicLib.Permutations;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Stores a <see cref="Permutation"/> as a sequence of integers.</summary>
[ConfigurationConverter]
public sealed class PermutationConverter : IConfigurationValueConverter<Permutation>
{
    public ParameterShape Describe() => IntegerSequence.Shape;

    public ConfigurationValue Encode(Permutation value) => IntegerSequence.Encode(value);

    public Permutation Decode(ConfigurationValue value) => new(IntegerSequence.Decode(value));
}
