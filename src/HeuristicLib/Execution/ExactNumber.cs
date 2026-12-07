using System.Globalization;
using System.Numerics;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Execution;

/// <summary>
/// A number read exactly, so that a parameter path converts it to another numeric type only when nothing is lost.
/// </summary>
/// <remarks>
/// A finite value is held as <c>Significand · 2^Twos · 5^Fives</c>, with no factor 2 or 5 left in the significand. Every
/// integer, binary floating-point and decimal value has this form. A zero, a NaN or an infinity read from a floating-point
/// type is held as <see cref="Special"/> instead, so that a negative zero keeps its sign.
/// </remarks>
internal readonly record struct ExactNumber(BigInteger Significand, int Twos, int Fives, double? Special, bool IsInteger)
{
    private static readonly BigInteger DecimalLimit = BigInteger.One << 96;

    /// <summary>Reads a number of any numeric type, or returns null for a value that is not a number.</summary>
    /// <exception cref="InvalidCastException">A number of another runtime does not fit the type it reports.</exception>
    /// <exception cref="OverflowException">A number of another runtime does not fit the type it reports.</exception>
    internal static ExactNumber? Read(IConvertible number) => number.GetTypeCode() switch
    {
        TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 =>
            FromInteger(number.ToInt64(CultureInfo.InvariantCulture)),
        TypeCode.UInt64 => FromInteger(number.ToUInt64(CultureInfo.InvariantCulture)),
        TypeCode.Single or TypeCode.Double => FromReal(number.ToDouble(CultureInfo.InvariantCulture)),
        TypeCode.Decimal => FromDecimal(number.ToDecimal(CultureInfo.InvariantCulture)),
        _ => null,
    };

    /// <summary>Returns the value as the numeric type <paramref name="code"/> names, or null when that type cannot hold it exactly.</summary>
    internal object? To(TypeCode code) => code switch
    {
        TypeCode.Single => ToBinary(significandBits: 24, minimumExponent: -149, maximumExponent: 128) is double real ? (float)real : null,
        TypeCode.Double => ToBinary(significandBits: 53, minimumExponent: -1074, maximumExponent: 1024),
        TypeCode.Decimal => ToDecimal(),
        _ => ToInteger() is BigInteger integer ? ToIntegerType(integer, code) : null,
    };

    /// <summary>Returns a number written as an integer as a count, and any other number as a fraction, as C# does.</summary>
    internal CountOrFraction? ToCountOrFraction()
    {
        if (IsInteger)
            return To(TypeCode.Int32) is int count ? CountOrFraction.FromCount(count) : null;
        return To(TypeCode.Double) is double fraction ? CountOrFraction.FromFraction(fraction) : null;
    }

    private static ExactNumber FromInteger(BigInteger value) => Normalize(value, 0, 0, isInteger: true);

    private static ExactNumber FromReal(double value)
    {
        if (value == 0 || !double.IsFinite(value))
            return new ExactNumber(BigInteger.Zero, 0, 0, value, IsInteger: false);
        var bits = BitConverter.DoubleToInt64Bits(value);
        var exponent = (int)((bits >> 52) & 0x7FF);
        var fraction = bits & 0xF_FFFF_FFFF_FFFFL;
        // A subnormal number has no implicit leading bit and the smallest exponent.
        var significand = exponent == 0 ? fraction : fraction | (1L << 52);
        var twos = exponent == 0 ? -1074 : exponent - 1075;
        return Normalize(value < 0 ? -significand : significand, twos, 0, isInteger: false);
    }

    private static ExactNumber FromDecimal(decimal value)
    {
        Span<int> parts = stackalloc int[4];
        decimal.GetBits(value, parts);
        var magnitude = ((BigInteger)(uint)parts[2] << 64) | ((BigInteger)(uint)parts[1] << 32) | (uint)parts[0];
        var scale = (parts[3] >> 16) & 0xFF;
        return Normalize(parts[3] < 0 ? -magnitude : magnitude, -scale, -scale, isInteger: false);
    }

    private static ExactNumber Normalize(BigInteger significand, int twos, int fives, bool isInteger)
    {
        if (significand.IsZero)
            return new ExactNumber(BigInteger.Zero, 0, 0, null, isInteger);
        while (significand.IsEven)
        {
            significand /= 2;
            twos++;
        }

        while (significand % 5 == 0)
        {
            significand /= 5;
            fives++;
        }

        return new ExactNumber(significand, twos, fives, null, isInteger);
    }

    private BigInteger? ToInteger()
    {
        if (Special is double special)
            return special == 0 ? BigInteger.Zero : null;
        if (Twos < 0 || Fives < 0)
            return null;
        return Significand * BigInteger.Pow(2, Twos) * BigInteger.Pow(5, Fives);
    }

    private static object? ToIntegerType(BigInteger value, TypeCode code) => code switch
    {
        TypeCode.SByte when value >= sbyte.MinValue && value <= sbyte.MaxValue => (sbyte)value,
        TypeCode.Byte when value >= byte.MinValue && value <= byte.MaxValue => (byte)value,
        TypeCode.Int16 when value >= short.MinValue && value <= short.MaxValue => (short)value,
        TypeCode.UInt16 when value >= ushort.MinValue && value <= ushort.MaxValue => (ushort)value,
        TypeCode.Int32 when value >= int.MinValue && value <= int.MaxValue => (int)value,
        TypeCode.UInt32 when value >= uint.MinValue && value <= uint.MaxValue => (uint)value,
        TypeCode.Int64 when value >= long.MinValue && value <= long.MaxValue => (long)value,
        TypeCode.UInt64 when value >= ulong.MinValue && value <= ulong.MaxValue => (ulong)value,
        _ => null,
    };

    // A binary floating-point type holds an odd integer of at most significandBits bits times a power of two whose
    // exponent lies between the type's smallest and its range. A factor of 5 must therefore not divide the denominator.
    private double? ToBinary(int significandBits, int minimumExponent, int maximumExponent)
    {
        if (Special is double special)
            return special;
        if (Fives < 0)
            return null;
        var odd = Significand * BigInteger.Pow(5, Fives);
        var length = (int)BigInteger.Abs(odd).GetBitLength();
        if (length > significandBits || Twos < minimumExponent || Twos + length > maximumExponent)
            return null;
        return Math.ScaleB((double)odd, Twos);
    }

    // A decimal holds an integer below 2^96 divided by 10^scale, with a scale of at most 28. The smallest scale that
    // clears the denominator gives the smallest integer, so if it does not fit, no scale does.
    private decimal? ToDecimal()
    {
        if (Special is double special)
            return special == 0 ? decimal.Zero : null;
        var scale = Math.Max(0, Math.Max(-Twos, -Fives));
        var integer = Significand * BigInteger.Pow(2, Twos + scale) * BigInteger.Pow(5, Fives + scale);
        var magnitude = BigInteger.Abs(integer);
        if (scale > 28 || magnitude >= DecimalLimit)
            return null;
        var low = (int)(uint)(magnitude & uint.MaxValue);
        var middle = (int)(uint)((magnitude >> 32) & uint.MaxValue);
        var high = (int)(uint)(magnitude >> 64);
        return new decimal(low, middle, high, integer.Sign < 0, (byte)scale);
    }
}
