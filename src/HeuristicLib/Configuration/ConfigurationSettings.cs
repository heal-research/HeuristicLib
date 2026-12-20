using System.Numerics;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Numerics;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Portable settings and semantic choices encoded by a type argument.</summary>
internal static class ConfigurationSettings
{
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

    internal static string ObservationName(Type type, string path)
    {
        foreach (var (name, definition) in Observations)
            if (type.IsGenericType && type.GetGenericTypeDefinition() == definition)
                return name;
        throw new InvalidOperationException($"{path}.Observation: unsupported observation {type}.");
    }

    internal static Value Encode(object? value, string path) => value switch
    {
        null => Value.Null,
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
        _ => throw new InvalidOperationException($"{path}: no portable representation for {value.GetType()}.")
    };

    internal static object Decode(Value value, Type target, string path)
    {
        var type = Nullable.GetUnderlyingType(target) ?? target;
        if (type == typeof(CountOrFraction))
        {
            if (value is Value.Real rate)
                return CountOrFraction.FromFraction(rate.Value);
            if (value is Value.Integer count && count.Value >= int.MinValue && count.Value <= int.MaxValue)
                return CountOrFraction.FromCount((int)count.Value);
        }
        if (type == typeof(RealVector) && value is Value.Sequence elements)
            return new RealVector(elements.Items.Select((item, i) => (double)Decode(item, typeof(double), $"{path}[{i}]")));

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
            _ => throw new InvalidOperationException($"{path}: value does not fit {target}.")
        };
    }
}
