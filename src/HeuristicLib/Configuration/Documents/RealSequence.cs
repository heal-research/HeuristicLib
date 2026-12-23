namespace HEAL.HeuristicLib.Configuration;

// The common form of the setting types that hold a list of real numbers.
internal static class RealSequence
{
    internal static ParameterShape Shape { get; } = new ParameterShape.Sequence(new ParameterShape.Real());

    internal static ConfigurationValue Encode(IEnumerable<double> values)
    {
        return new ConfigurationValue.Sequence([.. values.Select(value => (ConfigurationValue)value)]);
    }

    internal static double[] Decode(ConfigurationValue value)
    {
        if (value is not ConfigurationValue.Sequence sequence)
            throw new InvalidOperationException("expected a sequence of real numbers.");
        var numbers = new double[sequence.Items.Count];
        for (var i = 0; i < numbers.Length; i++)
        {
            numbers[i] = sequence.Items[i] is ConfigurationValue.Real number
                ? number.Value
                : throw new InvalidOperationException($"item {i} is not a real number.");
        }
        return numbers;
    }
}
