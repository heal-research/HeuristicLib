namespace HEAL.HeuristicLib.Configuration;

// The common form of the candidates that hold a list of integers.
internal static class IntegerSequence
{
    internal static ParameterShape Shape { get; } = new ParameterShape.Sequence(new ParameterShape.Integer());

    internal static ConfigurationValue Encode(IEnumerable<int> values)
    {
        return new ConfigurationValue.Sequence([.. values.Select(value => (ConfigurationValue)value)]);
    }

    internal static int[] Decode(ConfigurationValue value)
    {
        if (value is not ConfigurationValue.Sequence sequence)
            throw new InvalidOperationException("expected a sequence of integers.");
        return sequence.Items
            .Select((item, index) => item switch
            {
                ConfigurationValue.Integer number when number.Value >= int.MinValue && number.Value <= int.MaxValue => (int)number.Value,
                ConfigurationValue.Integer => throw new OverflowException($"item {index} cannot be represented as a 32-bit integer."),
                _ => throw new InvalidOperationException($"item {index} is not an integer.")
            })
            .ToArray();
    }
}
