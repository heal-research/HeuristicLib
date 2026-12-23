namespace HEAL.HeuristicLib.Configuration;

/// <summary>Stores a <see cref="TimeSpan"/> as an object whose field <c>Seconds</c> is a real number.</summary>
/// <remarks>
/// The field name tells a client the unit. Decoding rounds to the nearest tick of 100 nanoseconds, so any duration shorter
/// than seven years is restored exactly.
/// </remarks>
[ConfigurationConverter]
public sealed class TimeSpanConverter : IConfigurationValueConverter<TimeSpan>
{
    private const string Seconds = "Seconds";

    public ParameterShape Describe() => new ParameterShape.Object([(Seconds, new ParameterShape.Real())]);

    public ConfigurationValue Encode(TimeSpan value) => new ConfigurationValue.Data([(Seconds, value.TotalSeconds)]);

    public TimeSpan Decode(ConfigurationValue value)
    {
        if (value is not ConfigurationValue.Data { Fields: { Count: 1 } fields } || !fields.TryGetValue(Seconds, out var field)
            || field is not ConfigurationValue.Real { Value: var seconds } || double.IsNaN(seconds))
            throw new InvalidOperationException("expected an object with a number of Seconds.");

        var ticks = Math.Round(seconds * TimeSpan.TicksPerSecond);
        // The largest time span rounds up to this bound, and the cast saturates back to it.
        if (Math.Abs(ticks) > -(double)long.MinValue)
            throw new OverflowException("exceeds the longest time span.");
        return new TimeSpan((long)ticks);
    }
}
