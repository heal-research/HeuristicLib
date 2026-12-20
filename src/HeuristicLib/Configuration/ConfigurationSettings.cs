using System.Numerics;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Numerics;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Portable settings and semantic choices encoded by a type argument.</summary>
internal sealed class ConfigurationSettings
{
    private sealed record Conversion(ParameterShape Shape, Func<object, Value> Encode, Func<Value, object?> Decode);

    private readonly ImmutableDictionary<Type, Conversion> conversions;

    internal ConfigurationSettings() : this(ImmutableDictionary<Type, Conversion>.Empty) { }

    private ConfigurationSettings(ImmutableDictionary<Type, Conversion> conversions)
    {
        this.conversions = conversions;
    }

    internal ConfigurationSettings With<T>(IConfigurationValueConverter<T> converter)
    {
        ArgumentNullException.ThrowIfNull(converter);
        var type = typeof(T);
        if (Nullable.GetUnderlyingType(type) != null || typeof(IConfigurationNode).IsAssignableFrom(type) ||
            conversions.ContainsKey(type) || Shape(type) is not ParameterShape.Unknown)
            throw new ArgumentException($"Cannot register a converter for {type}.", nameof(converter));
        var shape = converter.Describe() ?? throw new ArgumentException("Missing converter shape.", nameof(converter));
        var conversion = new Conversion(shape, value => converter.Encode((T)value), value => converter.Decode(value));
        return new ConfigurationSettings(conversions.Add(type, conversion));
    }

    internal ParameterShape Shape(Type target)
    {
        var type = Nullable.GetUnderlyingType(target) ?? target;
        if (conversions.TryGetValue(type, out var conversion))
            return conversion.Shape;
        if (type == typeof(bool))
            return new ParameterShape.Boolean();
        if (type == typeof(string))
            return new ParameterShape.Text();
        if (type == typeof(int) || type == typeof(long))
            return new ParameterShape.Integer();
        if (type == typeof(double))
            return new ParameterShape.Real();
        if (type == typeof(decimal))
            return new ParameterShape.Decimal();
        if (type.IsEnum)
            return new ParameterShape.Enumeration([.. Enum.GetNames(type)]);
        if (type == typeof(RealVector))
            return new ParameterShape.Sequence(new ParameterShape.Real());
        if (type == typeof(CountOrFraction))
            return new ParameterShape.Choice([("Count", new ParameterShape.Integer()), ("Fraction", new ParameterShape.Real())]);
        if (type == typeof(CancellationToken) || typeof(Delegate).IsAssignableFrom(type))
            return new ParameterShape.Runtime();
        return new ParameterShape.Unknown();
    }

    private static readonly Dictionary<string, Type> Observations = new(StringComparer.Ordinal)
    {
        ["Calls"] = typeof(AlgorithmCallObservation<,>),
        ["Iterations"] = typeof(AlgorithmObservation<,>)
    };

    internal static ValueArray<string> ObservationNames { get; } = [.. Observations.Keys];

    internal static Type ObservationType(Value value, Type candidate, Type state, string path) =>
        value is Value.Text text && Observations.TryGetValue(text.Value, out var type)
            ? type.MakeGenericType(candidate, state)
            : throw new InvalidOperationException($"{path}: expected Calls or Iterations.");

    internal static string ObservationName(Type type)
    {
        foreach (var (name, definition) in Observations)
            if (type.IsGenericType && type.GetGenericTypeDefinition() == definition)
                return name;
        throw new InvalidOperationException($"unsupported observation {type}.");
    }

    internal static bool IsConversionError(Exception error) =>
        error is ArgumentException or InvalidOperationException or FormatException or OverflowException or KeyNotFoundException;

    internal Value Encode(object? value, Type target)
    {
        if (value == null)
            return Value.Null;
        var type = Nullable.GetUnderlyingType(target) ?? target;
        if (conversions.TryGetValue(type, out var conversion))
        {
            var encoded = conversion.Encode(value) ?? throw new InvalidOperationException("The converter returned null.");
            if (encoded == Value.Null)
                throw new InvalidOperationException("a non-null setting cannot encode as null.");
            return encoded;
        }
        if (type != value.GetType())
            throw new InvalidOperationException($"no portable representation for {target}.");
        return value switch
        {
            bool flag => flag,
            string text => text,
            int count => count,
            long count => count,
            double number => number,
            decimal number => number,
            CountOrFraction { Count: int count } => new Value.Integer(count),
            CountOrFraction { Fraction: double fraction } => new Value.Real(fraction),
            RealVector vector => new Value.Sequence([.. vector.Select(v => (Value)v)]),
            Enum choice when Enum.GetName(choice.GetType(), choice) is { } name => name,
            _ => throw new InvalidOperationException($"no portable representation for {value.GetType()}.")
        };
    }

    internal object? Decode(Value value, Type target, string path, List<ValidationDiagnostic> diagnostics)
    {
        try
        {
            if ((Nullable.GetUnderlyingType(target) ?? target) == typeof(RealVector) && value is Value.Sequence elements)
            {
                var coordinates = new double[elements.Items.Count];
                var before = diagnostics.Count;
                for (var i = 0; i < coordinates.Length; i++)
                    if (Decode(elements.Items[i], typeof(double), $"{path}[{i}]", diagnostics) is double coordinate)
                        coordinates[i] = coordinate;
                return diagnostics.Count == before ? new RealVector(coordinates) : null;
            }
            return DecodeScalar(value, target);
        }
        catch (Exception error) when (ConfigurationSettings.IsConversionError(error))
        {
            diagnostics.Add(new ValidationDiagnostic(path, error.Message));
            return null;
        }
    }

    private object DecodeScalar(Value value, Type target)
    {
        var type = Nullable.GetUnderlyingType(target) ?? target;
        if (conversions.TryGetValue(type, out var conversion))
            return conversion.Decode(value) ?? throw new InvalidOperationException("The converter returned null.");
        if (type == typeof(CountOrFraction))
        {
            if (value is Value.Real rate)
                return CountOrFraction.FromFraction(rate.Value);
            if (value is Value.Integer count && count.Value >= int.MinValue && count.Value <= int.MaxValue)
                return CountOrFraction.FromCount((int)count.Value);
        }

        return value switch
        {
            Value.Boolean flag when type == typeof(bool) => flag.Value,
            Value.Text text when type == typeof(string) => text.Value,
            Value.Text text when type.IsEnum && Enum.IsDefined(type, text.Value) => Enum.Parse(type, text.Value),
            Value.Integer n when type == typeof(int) && n.Value >= int.MinValue && n.Value <= int.MaxValue => (int)n.Value,
            Value.Integer n when type == typeof(long) && n.Value >= long.MinValue && n.Value <= long.MaxValue => (long)n.Value,
            Value.Integer n when type == typeof(double) && double.IsFinite((double)n.Value)
                && new BigInteger((double)n.Value) == n.Value => (double)n.Value,
            Value.Real number when type == typeof(double) => number.Value,
            Value.DecimalNumber number when type == typeof(decimal) => number.Value,
            _ => throw new InvalidOperationException($"value does not fit {target}.")
        };
    }
}
