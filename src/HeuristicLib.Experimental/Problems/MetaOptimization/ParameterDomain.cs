using System.Globalization;

namespace HEAL.HeuristicLib.Problems.MetaOptimization;

/// <summary>Creates the values a <see cref="ParameterSpace{TAlgorithm}"/> searches for one parameter.</summary>
/// <remarks>
/// The values belong to the experiment, not to the parameter: they say what to try, and the configuration still decides
/// which values it can run.
/// </remarks>
public static class ParameterDomain
{
    /// <summary>Every integer between two inclusive bounds.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The minimum exceeds the maximum.</exception>
    public static ParameterDomain<int> Between(int minimum, int maximum)
    {
        ThrowIfReversed(minimum, maximum);
        return new IntegerInterval(minimum, maximum);
    }

    /// <summary>Every real number between two inclusive bounds.</summary>
    /// <exception cref="ArgumentException">A bound is NaN.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The minimum exceeds the maximum.</exception>
    public static ParameterDomain<double> Between(double minimum, double maximum)
    {
        if (double.IsNaN(minimum) || double.IsNaN(maximum))
            throw new ArgumentException("A bound must not be NaN.", double.IsNaN(minimum) ? nameof(minimum) : nameof(maximum));
        ThrowIfReversed(minimum, maximum);
        return new RealInterval(minimum, maximum);
    }

    /// <summary>Every integer between two inclusive bounds, searched on a logarithmic scale.</summary>
    /// <remarks>
    /// Use it for a setting that spans orders of magnitude, such as a population size from 10 to 1000: the search then
    /// spends as much effort on 10 to 100 as on 100 to 1000.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The minimum is not positive or exceeds the maximum.</exception>
    public static ParameterDomain<int> LogBetween(int minimum, int maximum)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimum);
        ThrowIfReversed(minimum, maximum);
        return new LogIntegerInterval(minimum, maximum);
    }

    /// <summary>Every real number between two inclusive bounds, searched on a logarithmic scale.</summary>
    /// <inheritdoc cref="LogBetween(int, int)" path="/remarks"/>
    /// <exception cref="ArgumentOutOfRangeException">A bound is not positive and finite, or the minimum exceeds the maximum.</exception>
    public static ParameterDomain<double> LogBetween(double minimum, double maximum)
    {
        if (!(minimum > 0.0))
            throw new ArgumentOutOfRangeException(nameof(minimum), minimum, "The minimum of a logarithmic scale must be positive.");
        if (!double.IsFinite(maximum))
            throw new ArgumentOutOfRangeException(nameof(maximum), maximum, "The maximum of a logarithmic scale must be finite.");
        ThrowIfReversed(minimum, maximum);
        return new LogRealInterval(minimum, maximum);
    }

    /// <summary>The listed values, such as a few tournament sizes or several operators.</summary>
    /// <exception cref="ArgumentException">No value is supplied.</exception>
    public static ParameterDomain<T> OneOf<T>(params IReadOnlyList<T> values)
    {
        if (values.Count == 0)
            throw new ArgumentException("Supply at least one value.", nameof(values));
        return new Choice<T>(values.ToValueArray());
    }

    private static void ThrowIfReversed<T>(T minimum, T maximum) where T : IComparable<T>
    {
        if (minimum.CompareTo(maximum) > 0)
            throw new ArgumentOutOfRangeException(nameof(minimum), minimum, string.Create(CultureInfo.InvariantCulture, $"The minimum must not exceed the maximum {maximum}."));
    }

    private sealed record IntegerInterval(int Minimum, int Maximum) : ParameterDomain<int>
    {
        internal override IGenotypePosition Position => new IntegerPosition(Minimum, Maximum, static position => position);
    }

    private sealed record RealInterval(double Minimum, double Maximum) : ParameterDomain<double>
    {
        internal override IGenotypePosition Position => new RealPosition(Minimum, Maximum, static position => position);
    }

    // Half a step beyond each bound gives the first and last integer the same share of the scale as their neighbors.
    private sealed record LogIntegerInterval(int Minimum, int Maximum) : ParameterDomain<int>
    {
        internal override IGenotypePosition Position => new RealPosition(Math.Log(Minimum - 0.5), Math.Log(Maximum + 0.5),
            position => (int)Math.Clamp(Math.Round(Math.Exp(position)), Minimum, Maximum));
    }

    // The exponential of a logarithm can miss a bound by a rounding error in either direction.
    private sealed record LogRealInterval(double Minimum, double Maximum) : ParameterDomain<double>
    {
        internal override IGenotypePosition Position => new RealPosition(Math.Log(Minimum), Math.Log(Maximum), position => Decode(position));

        private double Decode(double position)
        {
            if (position <= Math.Log(Minimum))
                return Minimum;
            return position >= Math.Log(Maximum) ? Maximum : Math.Clamp(Math.Exp(position), Minimum, Maximum);
        }
    }

    private sealed record Choice<T>(ValueArray<T> Values) : ParameterDomain<T>
    {
        internal override IReadOnlyList<T> Choices => Values;

        internal override IGenotypePosition Position => new IntegerPosition(0, Values.Count - 1, position => Values[position]);
    }
}

/// <summary>The values a <see cref="ParameterSpace{TAlgorithm}"/> searches for one parameter of type <typeparamref name="T"/>.</summary>
/// <remarks>Create them with <see cref="ParameterDomain"/>.</remarks>
public abstract record ParameterDomain<T> : IParameterDomain
{
    private protected ParameterDomain()
    {
    }

    IGenotypePosition IParameterDomain.Position => Position;

    internal abstract IGenotypePosition Position { get; }

    // The listed values, or none for an interval.
    internal virtual IReadOnlyList<T> Choices => [];
}

// The genotype position that encodes the values of one parameter, whatever their type.
internal interface IParameterDomain
{
    IGenotypePosition Position { get; }
}

// One position of the genotype: its bounds and the value each number on it stands for.
internal interface IGenotypePosition;

internal sealed record RealPosition(double Minimum, double Maximum, Func<double, object?> Decode) : IGenotypePosition;

internal sealed record IntegerPosition(int Minimum, int Maximum, Func<int, object?> Decode) : IGenotypePosition;
