using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Stores a <see cref="CountOrFraction"/> as an integer count or a real fraction.</summary>
/// <remarks>The value kind selects the case, so <c>1</c> is a count and <c>1.0</c> is a fraction. JSON keeps an integral
/// fraction distinct with the <c>$real</c> tag.</remarks>
[ConfigurationConverter]
public sealed class CountOrFractionConverter : IConfigurationValueConverter<CountOrFraction>
{
    public ParameterShape Describe()
    {
        return new ParameterShape.Choice([("Count", new ParameterShape.Integer()), ("Fraction", new ParameterShape.Real())]);
    }

    public ConfigurationValue Encode(CountOrFraction value)
    {
        return value.Count is int count ? new ConfigurationValue.Integer(count) : new ConfigurationValue.Real(value.Fraction!.Value);
    }

    public CountOrFraction Decode(ConfigurationValue value)
    {
        return value switch
        {
            ConfigurationValue.Real fraction => CountOrFraction.FromFraction(fraction.Value),
            ConfigurationValue.Integer count when count.Value >= int.MinValue && count.Value <= int.MaxValue =>
                CountOrFraction.FromCount((int)count.Value),
            ConfigurationValue.Integer => throw new OverflowException("cannot be represented by this setting."),
            _ => throw new InvalidOperationException("expected an integer count or a real fraction.")
        };
    }
}
