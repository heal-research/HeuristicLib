using System.Globalization;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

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

    // Converts a number to a declared numeric type, or to a CountOrFraction, when converting the result back gives the
    // same number, which is what values from interop and serialized data need; anything else is left for the parameter to
    // reject. A CountOrFraction takes an integer as a count and any other number as a fraction. Enumeration values do not
    // convert.
    private static object? Convert(object? value, Target target, string path)
    {
        var type = Nullable.GetUnderlyingType(target.Parameter.ValueType) ?? target.Parameter.ValueType;
        if (value is Enum || type.IsEnum || type.IsInstanceOfType(value) || value is not IConvertible number || !IsNumber(number.GetTypeCode()) ||
            (!IsNumber(Type.GetTypeCode(type)) && type != typeof(CountOrFraction)))
            return value;
        try
        {
            // Reading the number as the type it reports lets numbers of other runtimes, such as Python integers, convert.
            var source = System.Convert.ChangeType(number, number.GetTypeCode(), CultureInfo.InvariantCulture);
            if (type != typeof(CountOrFraction))
                return RoundTrip(source, type) ?? value;
            if (number.GetTypeCode() <= TypeCode.UInt64)
                return RoundTrip(source, typeof(int)) is int count ? CountOrFraction.FromCount(count) : value;
            return RoundTrip(source, typeof(double)) is double fraction ? CountOrFraction.FromFraction(fraction) : value;
        }
        catch (Exception exception) when (exception is InvalidCastException or OverflowException)
        {
            throw new ArgumentException(Rejection(path, target, value), nameof(value), exception);
        }
    }

    // Converts the number to the type, or returns null when converting the result back does not give the same number.
    private static object? RoundTrip(object number, Type type)
    {
        var converted = System.Convert.ChangeType(number, type, CultureInfo.InvariantCulture);
        return Equals(System.Convert.ChangeType(converted, number.GetType(), CultureInfo.InvariantCulture), number) ? converted : null;
    }

    private static bool IsNumber(TypeCode code) => code is >= TypeCode.SByte and <= TypeCode.Decimal;

    private static string Rejection(string path, Target target, object? value)
    {
        var declared = ExecutionSignature.Name(target.Parameter.ValueType);
        var isList = (target.Parameter.HoldsList || target.Parameter.HoldsReferences) && target.Index is null;
        return $"'{path}' is declared as {(isList ? $"a ValueArray<{declared}>" : declared)} and cannot hold {Describe(value)}.";
    }
}
