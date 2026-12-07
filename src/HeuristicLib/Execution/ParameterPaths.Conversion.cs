using System.Globalization;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Execution;

// Fits a value set by path to the declared type of the parameter it names.
internal static partial class ParameterPathResolution
{
    // Returns the value as the parameter or list entry a path names holds it, or throws when that cannot hold it.
    internal static object? Fit(Target target, object? value, string path)
    {
        var converted = Convert(value, target, path);
        var fits = target.Index is null
            ? target.Parameter.AcceptsValue(converted)
            : converted is IConfigurationNode && target.Parameter.ValueType.IsInstanceOfType(converted);
        return fits ? converted : throw new ArgumentException(Rejection(path, target, value), nameof(value));
    }

    // Converts a number to the declared int, long or double, or to a CountOrFraction, when nothing is lost, which is what
    // values from interop and serialized data need; anything else is left for the parameter to reject. Integers up to a
    // long, floats and doubles convert; decimals, unsigned longs and enumeration values do not. A value is read through
    // IConvertible, so that numbers of other runtimes, such as Python integers, convert as well.
    private static object? Convert(object? value, Target target, string path)
    {
        var type = Nullable.GetUnderlyingType(target.Parameter.ValueType) ?? target.Parameter.ValueType;
        var code = Type.GetTypeCode(type);
        if (value is Enum || type.IsEnum || type.IsInstanceOfType(value) || value is not IConvertible number ||
            (code is not (TypeCode.Int32 or TypeCode.Int64 or TypeCode.Double) && type != typeof(CountOrFraction)))
            return value;
        // The casts are checked, because an unchecked cast from a double out of range saturates: the double 2^63 that
        // long.MaxValue rounds to would turn back into long.MaxValue and pass as exact.
        try
        {
            return (code, Widen(number)) switch
            {
                (TypeCode.Int32, long integer) => checked((int)integer),
                (TypeCode.Int32, double real) when double.IsInteger(real) => checked((int)real),
                (TypeCode.Int64, long integer) => integer,
                (TypeCode.Int64, double real) when double.IsInteger(real) => checked((long)real),
                (TypeCode.Double, double real) => real,
                (TypeCode.Double, long integer) when checked((long)(double)integer) == integer => (double)integer,
                // The type left is CountOrFraction, where the type of the number decides as in C#: 1 is a count and 1.0 a fraction.
                (TypeCode.Object, long integer) => CountOrFraction.FromCount(checked((int)integer)),
                (TypeCode.Object, double fraction) => CountOrFraction.FromFraction(fraction),
                _ => value,
            };
        }
        catch (Exception exception) when (exception is InvalidCastException or OverflowException)
        {
            throw new ArgumentException(Rejection(path, target, value), nameof(value), exception);
        }
    }

    // Reads an integer up to a long as a long and a float or double as a double, or returns null for any other value. A
    // number of another runtime can report a type its value does not fit, such as a Python integer beyond the range of a
    // long, and then throws.
    private static object? Widen(IConvertible number)
    {
        return number.GetTypeCode() switch
        {
            TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 =>
                (object)number.ToInt64(CultureInfo.InvariantCulture),
            TypeCode.Single or TypeCode.Double => number.ToDouble(CultureInfo.InvariantCulture),
            _ => null,
        };
    }

    private static string Rejection(string path, Target target, object? value)
    {
        var declared = ExecutionSignature.Name(target.Parameter.ValueType);
        return $"'{path}' is declared as {(target.Parameter.HoldsList && target.Index is null ? $"a ValueArray<{declared}>" : declared)} and cannot hold {Describe(value)}.";
    }
}
