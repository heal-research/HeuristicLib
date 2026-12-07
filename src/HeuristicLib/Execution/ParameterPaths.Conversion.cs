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

    // Converts a number to a declared numeric type, or to a CountOrFraction, when nothing is lost, which is what values
    // from interop and serialized data need; anything else is left for the parameter to reject. Every integer, binary
    // floating-point and decimal type converts to every other one whose range and precision hold the value exactly. A
    // NaN or an infinity converts to a float or a double only, and enumeration values do not convert. A value is read
    // through IConvertible, so that numbers of other runtimes, such as Python integers, convert as well.
    private static object? Convert(object? value, Target target, string path)
    {
        var type = Nullable.GetUnderlyingType(target.Parameter.ValueType) ?? target.Parameter.ValueType;
        var code = Type.GetTypeCode(type);
        if (value is Enum || type.IsEnum || type.IsInstanceOfType(value) || value is not IConvertible number ||
            (!IsNumber(code) && type != typeof(CountOrFraction)))
            return value;
        ExactNumber? read;
        try
        {
            read = ExactNumber.Read(number);
        }
        catch (Exception exception) when (exception is InvalidCastException or OverflowException)
        {
            throw new ArgumentException(Rejection(path, target, value), nameof(value), exception);
        }

        if (read is not ExactNumber exact)
            return value;
        var converted = type == typeof(CountOrFraction) ? exact.ToCountOrFraction() : exact.To(code);
        return converted ?? value;
    }

    private static bool IsNumber(TypeCode code) => code is >= TypeCode.SByte and <= TypeCode.Decimal;

    private static string Rejection(string path, Target target, object? value)
    {
        var declared = ExecutionSignature.Name(target.Parameter.ValueType);
        return $"'{path}' is declared as {(target.Parameter.HoldsList && target.Index is null ? $"a ValueArray<{declared}>" : declared)} and cannot hold {Describe(value)}.";
    }
}
