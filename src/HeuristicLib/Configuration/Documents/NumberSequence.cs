using System.Globalization;
using System.Numerics;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Computes the values of a numeric dimension in decimal arithmetic, so that they equal the list a person would write.</summary>
/// <remarks>
/// Each value is rounded once, when it is complete. The values stop shortly after the permitted number of candidates, which
/// tells the caller that there are too many. A sequence with an error still returns the values that it computed.
/// </remarks>
internal static class NumberSequence
{
    // Far more than a double holds, so rounding a longer product to it does not change the double.
    private const int MaximumDigits = 100;

    private const int MaximumCount = ConfigurationLimits.Candidates + 1;

    private static readonly BigInteger TooManyDigits = BigInteger.Pow(10, MaximumDigits);

    internal static (IReadOnlyList<Value> Values, string? Error) Linear(Value start, Value stop, Value step)
    {
        if (Malformed(("start", start), ("stop", stop), ("step", step)) is string malformed)
            return ([], malformed);
        var (first, last, change) = (Number.Of(start), Number.Of(stop), Number.Of(step));
        if (change.IsZero)
            return ([], "'step' must not be zero.");
        if (last.CompareTo(first) is not 0 and var direction && direction != change.Sign)
            return ([], "'step' leads away from 'stop'.");
        return Values(first, last, number => number + change, change.Sign, [start, stop, step], "step", mayRound: false);
    }

    internal static (IReadOnlyList<Value> Values, string? Error) Geometric(Value start, Value stop, Value factor)
    {
        if (Malformed(("start", start), ("stop", stop), ("factor", factor)) is string malformed)
            return ([], malformed);
        var (first, last, change) = (Number.Of(start), Number.Of(stop), Number.Of(factor));
        if (first.IsZero || last.Sign != first.Sign)
            return ([], "'start' and 'stop' must have the same sign and not be zero.");
        var growth = change.CompareTo(Number.One);
        if (change.Sign <= 0 || growth == 0)
            return ([], "'factor' must be positive and not one.");
        if (last.CompareTo(first) is not 0 and var direction && direction != growth * first.Sign)
            return ([], "'factor' leads away from 'stop'.");
        // The powers of a factor can have more digits than a double, such as the 20th power of 1.1. An integer that no double
        // holds could only be reached by accident.
        var mayRound = stop is not Value.Integer integer || new BigInteger((double)integer.Value) == integer.Value;
        return Values(first, last, number => number * change, growth * first.Sign, [start, stop, factor], "factor", mayRound);
    }

    private static string? Malformed(params (string Name, Value Value)[] operands)
    {
        foreach (var (name, value) in operands)
        {
            if (value is not Value.Integer && !(value is Value.Real real && double.IsFinite(real.Value)))
                return $"'{name}' must be an integer or a finite real number.";
            if (value is Value.Integer integer && BigInteger.Abs(integer.Value) >= TooManyDigits)
                return $"'{name}' has more than {MaximumDigits} digits.";
        }
        return null;
    }

    private static (IReadOnlyList<Value> Values, string? Error) Values(
        Number start, Number stop, Func<Number, Number> next, int direction, Value[] operands, string change, bool mayRound)
    {
        var isInteger = operands.All(operand => operand is Value.Integer);
        var end = stop.ToValue(isInteger);
        var values = new List<Value>();
        var number = start;
        while (values.Count < MaximumCount)
        {
            var value = number.ToValue(isInteger);
            var position = number.CompareTo(stop);
            var isLast = position == 0 || (mayRound && values.Count > 0 && value == end);
            if (!isLast && position == direction)
            {
                return (values, values[^1] == end
                    ? "does not reach 'stop' exactly. The last value before it equals it only after rounding. List the values instead."
                    : $"does not reach 'stop'. The last value before it is {Text(values[^1])}.");
            }
            if (values.Count > 0 && value == values[^1])
                return (values, $"'{change}' is too small to tell neighboring values apart.");
            values.Add(value);
            if (isLast)
                break;
            number = next(number);
        }
        return (values, null);
    }

    private static string Text(Value value)
    {
        return value is Value.Real real
            ? real.Value.ToString("R", CultureInfo.InvariantCulture)
            : ((Value.Integer)value).Value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The number <c>Digits × 10^Exponent</c>. Sums are exact and products keep the leading digits.</summary>
    private readonly record struct Number(BigInteger Digits, int Exponent)
    {
        public static Number One => new(1, 0);

        public bool IsZero => Digits.IsZero;

        public int Sign => Digits.Sign;

        /// <summary>The number as written. For a double, this is the shortest decimal that reads back as the same double.</summary>
        public static Number Of(Value value)
        {
            if (value is Value.Integer integer)
                return new(integer.Value, 0);
            // A text such as -0.25 or 2.5E-07.
            var parts = ((Value.Real)value).Value.ToString("R", CultureInfo.InvariantCulture).Split('E');
            var exponent = parts.Length == 1 ? 0 : int.Parse(parts[1], CultureInfo.InvariantCulture);
            var point = parts[0].IndexOf('.');
            var fraction = point < 0 ? 0 : parts[0].Length - point - 1;
            var digits = parts[0].Replace(".", "", StringComparison.Ordinal);
            return new(BigInteger.Parse(digits, CultureInfo.InvariantCulture), exponent - fraction);
        }

        public static Number operator +(Number left, Number right)
        {
            var exponent = Math.Min(left.Exponent, right.Exponent);
            return new(left.DigitsAt(exponent) + right.DigitsAt(exponent), exponent);
        }

        public static Number operator *(Number left, Number right)
        {
            var digits = left.Digits * right.Digits;
            var excess = (int)BigInteger.Log10(BigInteger.Abs(digits)) - MaximumDigits;
            return excess <= 0
                ? new(digits, left.Exponent + right.Exponent)
                : new(digits / BigInteger.Pow(10, excess), left.Exponent + right.Exponent + excess);
        }

        public int CompareTo(Number other)
        {
            var exponent = Math.Min(Exponent, other.Exponent);
            return Math.Sign(DigitsAt(exponent).CompareTo(other.DigitsAt(exponent)));
        }

        public Value ToValue(bool isInteger)
        {
            return isInteger
                ? new Value.Integer(DigitsAt(0))
                : new Value.Real(double.Parse($"{Digits}E{Exponent}", NumberStyles.Float, CultureInfo.InvariantCulture));
        }

        private BigInteger DigitsAt(int exponent) => Digits * BigInteger.Pow(10, Exponent - exponent);
    }
}
