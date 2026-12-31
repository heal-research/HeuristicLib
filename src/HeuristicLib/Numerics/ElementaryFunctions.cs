using System.Numerics;
using System.Numerics.Tensors;
using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib.Numerics;

// This notice covers the parts that follow fdlibm and its successors in FreeBSD. Each of them names its source.
/*
 * ====================================================
 * Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.
 *
 * Developed at SunSoft, a Sun Microsystems, Inc. business.
 * Permission to use, copy, modify, and distribute this
 * software is freely granted, provided that this notice
 * is preserved.
 * ====================================================
 */

/// <summary>Elementary functions whose result depends on nothing but the operands.</summary>
/// <remarks>
/// <para>
/// <see cref="TensorPrimitives"/> chooses between calculations by the address of a column, by the neighbors of a number
/// and by how often the code ran. A difference in the last digit is enough to send a search down another path. Here, a
/// number goes through the same steps in a column, in the rows that do not fill a vector and alone. The largest error
/// found in a comparison with more digits is 2.4 units in the last place, for tanh.
/// </para>
/// <para>
/// The sources are the files of fdlibm (https://www.netlib.org/fdlibm/) and their successors in FreeBSD
/// (https://github.com/freebsd/freebsd-src/tree/main/lib/msun/src). A part that names no source is plain mathematics or a
/// common method, written for this library.
/// </para>
/// <para>
/// A fused multiply-add rounds only once. It therefore gives the rounding error of a product, and it keeps the digits that
/// remain when a multiple of ln(2) or pi/2 is subtracted. A "rest" holds the digits of a number that do not fit into its
/// double.
/// </para>
/// </remarks>
internal static class ElementaryFunctions
{
    // Added to a smaller number, 1.5 * 2^52 leaves no digits after the point.
    private const double RoundingShift = 6755399441055744.0;

    // e_log.c of fdlibm: ln2_hi and ln2_lo. The product of the first one and a whole number below 2000 is exact.
    private const double Ln2 = 6.93147180369123816490e-01;
    private const double Ln2Rest = 1.90821492927058770002e-10;

    // From this number on, a positive double has all its digits.
    private const double SmallestOrdinary = 2.2250738585072014e-308;

    // Up to this size of x, exp(x) and exp(-x) are ordinary numbers.
    private const double LargestOrdinaryExponent = 700.0;

    // From this size on, exp(x) is zero or infinite.
    private const double LargestExponent = 750.0;

    // Up to this size, ReduceByHalfPi has enough digits of pi/2, also for an angle close to a multiple of it.
    private const double LargestAngle = 1e6;

    /// <remarks>
    /// A type instead of a delegate, because calling a delegate for each vector makes a short function a third slower. The
    /// long functions sin, cos, tan and pow forbid inlining. Inside the loop, the compiler optimizes them so poorly that
    /// they take three to six times as long.
    /// </remarks>
    internal interface IFunction
    {
        static abstract Vector<double> Apply(Vector<double> x);
    }

    internal static double Calculate<TFunction>(double x)
        where TFunction : IFunction
    {
        return TFunction.Apply(new Vector<double>(x)).ToScalar();
    }

    internal static void Calculate<TFunction>(ReadOnlySpan<double> x, Span<double> result)
        where TFunction : IFunction
    {
        var row = 0;
        var vectorizedCount = TensorPrimitivesEx.VectorizedCount(x.Length);
        for (; row < vectorizedCount; row += Vector<double>.Count)
            TFunction.Apply(new Vector<double>(x.Slice(row))).CopyTo(result.Slice(row));

        for (; row < x.Length; row++)
            result[row] = Calculate<TFunction>(x[row]);
    }

    internal static double Pow(double x, double y) => Pow(new Vector<double>(x), new Vector<double>(y)).ToScalar();

    internal static void Pow(Operand x, Operand y, Span<double> result)
    {
        var row = 0;
        var vectorizedCount = TensorPrimitivesEx.VectorizedCount(result.Length);
        for (; row < vectorizedCount; row += Vector<double>.Count)
            Pow(x.GetVector(row), y.GetVector(row)).CopyTo(result.Slice(row));

        for (; row < result.Length; row++)
            result[row] = Pow(x[row], y[row]);
    }

    internal readonly struct Exp : IFunction
    {
        public static Vector<double> Apply(Vector<double> x) => ExpOfSum(x, Vector<double>.Zero);
    }

    /// <remarks>
    /// It is <c>e / (e + 2)</c> with <c>e = exp(2x) - 1</c>, which keeps the digits of a small operand. The file
    /// <c>s_tanh.c</c> of fdlibm has it as <c>-t / (t + 2)</c> with <c>t = exp(-2x) - 1</c>.
    /// </remarks>
    internal readonly struct Tanh : IFunction
    {
        public static Vector<double> Apply(Vector<double> x)
        {
            // From 22 on, the result rounds to one.
            var remainder = ReduceByLn2(Limit(Vector.Abs(x) * 2.0, 44.0), out var exponent);
            var power = Scale(Vector<double>.One, exponent);
            var difference = Vector.FusedMultiplyAdd(power, ExpMinusOne(remainder), power - Vector<double>.One);
            return Vector.CopySign(difference / (difference + new Vector<double>(2.0)), x);
        }
    }

    internal readonly struct Sinh : IFunction
    {
        public static Vector<double> Apply(Vector<double> x)
        {
            var size = Vector.Abs(x);
            SinhCosh(size, out var sinh, out _);
            return Vector.CopySign(ReplaceHyperbolicOfLarge(size, sinh), x);
        }
    }

    internal readonly struct Cosh : IFunction
    {
        public static Vector<double> Apply(Vector<double> x)
        {
            var size = Vector.Abs(x);
            SinhCosh(size, out _, out var cosh);
            return ReplaceHyperbolicOfLarge(size, cosh);
        }
    }

    /// <remarks>
    /// Follows <c>__ieee754_log</c> in <c>e_log.c</c> of fdlibm, without its shortcuts for operands close to a power of two.
    /// Special operands have a method of their own, which makes the calculation of whole formulas up to 8 % faster.
    /// </remarks>
    internal readonly struct Log : IFunction
    {
        public static Vector<double> Apply(Vector<double> x)
        {
            return AreOrdinary(x) ? OfOrdinary(x, Vector<long>.Zero) : OfSpecial(x);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Vector<double> OfSpecial(Vector<double> x)
        {
            return ReplaceSpecialLogs(x, OfOrdinary(EnlargeTiny(x, out var correction), correction));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector<double> OfOrdinary(Vector<double> x, Vector<long> correction)
        {
            var fraction = SplitOrdinary(x, correction, out var exponent) - Vector<double>.One;
            var halfSquare = fraction * fraction * 0.5;
            var small = MultiplyAdd(exponent, Ln2Rest, LogRemainder(fraction, halfSquare));
            return MultiplyAdd(exponent, Ln2, small - halfSquare + fraction);
        }
    }

    /// <remarks>Follows <c>log2</c> in <c>e_log2.c</c> of FreeBSD, with its constants <c>ivln2hi</c> and <c>ivln2lo</c>.</remarks>
    internal readonly struct Log2 : IFunction
    {
        public static Vector<double> Apply(Vector<double> x)
        {
            return LogToBase(x, 1.44269504072144627571e+00, 1.67517131648865118353e-10, logOfTwo: 1.0, logOfTwoRest: 0.0);
        }
    }

    /// <remarks>
    /// Follows <c>log10</c> in <c>e_log10.c</c> of FreeBSD, with its constants <c>ivln10hi</c>, <c>ivln10lo</c>,
    /// <c>log10_2hi</c> and <c>log10_2lo</c>.
    /// </remarks>
    internal readonly struct Log10 : IFunction
    {
        public static Vector<double> Apply(Vector<double> x)
        {
            return LogToBase(
                x, 4.34294481878168880939e-01, 2.50829467116452752298e-11,
                logOfTwo: 3.01029995663611771306e-01, logOfTwoRest: 3.69423907715893078616e-13);
        }
    }

    internal readonly struct Sin : IFunction
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Vector<double> Apply(Vector<double> x)
        {
            var result = SinOfSum(x, quarters: 0);
            return AreWithin(x, LargestAngle) ? result : ReplaceLargeAngles(x, result, static angle => Math.Sin(angle));
        }
    }

    internal readonly struct Cos : IFunction
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Vector<double> Apply(Vector<double> x)
        {
            var result = SinOfSum(x, quarters: 1);
            return AreWithin(x, LargestAngle) ? result : ReplaceLargeAngles(x, result, static angle => Math.Cos(angle));
        }
    }

    internal readonly struct Tan : IFunction
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Vector<double> Apply(Vector<double> x)
        {
            SinCosOfRemainder(x, out var sin, out var cos, out var quarter);
            var isOdd = IsOdd(quarter);
            var result = Vector.ConditionalSelect(isOdd, -cos, sin) / Vector.ConditionalSelect(isOdd, sin, cos);
            return AreWithin(x, LargestAngle) ? result : ReplaceLargeAngles(x, result, static angle => Math.Tan(angle));
        }
    }

    /// <summary>Returns exp(x + rest) for a rest that does not change the digits of x.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> ExpOfSum(Vector<double> x, Vector<double> rest)
    {
        if (!AreWithin(x, LargestOrdinaryExponent))
            return ExpOfLargeSum(x, rest);

        var remainder = ReduceByLn2(x, out var exponent) + rest;
        return Scale(Vector<double>.One + ExpMinusOne(remainder), exponent);
    }

    /// <summary>Does the same as <see cref="ExpOfSum"/> if a result can be infinite, zero or close to it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Vector<double> ExpOfLargeSum(Vector<double> x, Vector<double> rest)
    {
        // The rest of an infinite number is missing.
        var limit = new Vector<double>(LargestExponent);
        rest = Vector.ConditionalSelect(Vector.LessThanOrEqual(Vector.Abs(x), limit), rest, Vector<double>.Zero);
        var limited = Vector.Clamp(x, -limit, limit);
        var remainder = ReduceByLn2(limited, out var exponent) + rest;

        // Two powers, because the power of two itself can be too large or too small for a double. Scaling the sum directly
        // would turn some missing numbers into ordinary or infinite ones, because it changes their bits.
        var half = exponent >> 1;
        var power = Scale(Vector<double>.One, half);
        var otherPower = Scale(Vector<double>.One, exponent - half);
        return (Vector<double>.One + ExpMinusOne(remainder)) * power * otherPower;
    }

    /// <summary>
    /// Returns sinh(x) and cosh(x) for x from 0 to <see cref="LargestOrdinaryExponent"/>. A larger x counts as this limit.
    /// </summary>
    /// <remarks>
    /// With <c>x = k ln(2) + r</c>, the addition theorems need only powers of two and the Taylor series of sinh(r) and
    /// cosh(r). Unlike the difference of exp(x) and exp(-x), they keep the digits of a small x.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void SinhCosh(Vector<double> x, out Vector<double> sinh, out Vector<double> cosh)
    {
        var remainder = ReduceByLn2(Limit(x, LargestOrdinaryExponent), out var exponent);
        var half = new Vector<double>(0.5);
        var halfPower = Scale(half, exponent);
        var halfInverse = Scale(half, -exponent);
        var sinhOfPower = halfPower - halfInverse;
        var coshOfPower = halfPower + halfInverse;

        var square = remainder * remainder;
        var fourthPower = square * square;
        var sinhSeries = MultiplyAdd(square, 1.0 / 6227020800.0, 1.0 / 39916800.0);
        sinhSeries = Vector.FusedMultiplyAdd(sinhSeries, fourthPower, MultiplyAdd(square, 1.0 / 362880.0, 1.0 / 5040.0));
        sinhSeries = Vector.FusedMultiplyAdd(sinhSeries, fourthPower, MultiplyAdd(square, 1.0 / 120.0, 1.0 / 6.0));
        var coshSeries = MultiplyAdd(square, 1.0 / 479001600.0, 1.0 / 3628800.0);
        coshSeries = Vector.FusedMultiplyAdd(coshSeries, fourthPower, MultiplyAdd(square, 1.0 / 40320.0, 1.0 / 720.0));
        coshSeries = Vector.FusedMultiplyAdd(coshSeries, fourthPower, MultiplyAdd(square, 1.0 / 24.0, 1.0 / 2.0));
        var sinhOfRemainder = Vector.FusedMultiplyAdd(sinhSeries, square * remainder, remainder);
        var coshMinusOne = coshSeries * square;

        sinh = sinhOfPower + Vector.FusedMultiplyAdd(sinhOfPower, coshMinusOne, coshOfPower * sinhOfRemainder);
        cosh = coshOfPower + Vector.FusedMultiplyAdd(coshOfPower, coshMinusOne, sinhOfPower * sinhOfRemainder);
    }

    /// <summary>Sets sinh(x) or cosh(x) to exp(x) / 2 = exp(x - ln(2)) if x is large, where all three have the same digits.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> ReplaceHyperbolicOfLarge(Vector<double> x, Vector<double> result)
    {
        if (AreWithin(x, LargestOrdinaryExponent))
            return result;

        var isLarge = Vector.GreaterThan(x, new Vector<double>(LargestOrdinaryExponent));
        var halfOfExp = ExpOfLargeSum(x - new Vector<double>(Ln2), new Vector<double>(-Ln2Rest));
        return Vector.ConditionalSelect(isLarge, halfOfExp, result);
    }

    /// <summary>Returns exp(x) - 1 for x between -ln(2)/2 and ln(2)/2.</summary>
    /// <remarks>
    /// The Taylor series up to the 13th power. Pairs of terms are joined with the powers 2, 4 and 8 of x, because the
    /// processor calculates independent parts at the same time.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> ExpMinusOne(Vector<double> x)
    {
        var square = x * x;
        var fourthPower = square * square;
        var first = MultiplyAdd(x, 1.0 / 120.0, 1.0 / 24.0);
        first = Vector.FusedMultiplyAdd(first, square, MultiplyAdd(x, 1.0 / 6.0, 1.0 / 2.0));
        var second = MultiplyAdd(x, 1.0 / 362880.0, 1.0 / 40320.0);
        second = Vector.FusedMultiplyAdd(second, square, MultiplyAdd(x, 1.0 / 5040.0, 1.0 / 720.0));
        var third = MultiplyAdd(x, 1.0 / 6227020800.0, 1.0 / 479001600.0);
        third = Vector.FusedMultiplyAdd(third, square, MultiplyAdd(x, 1.0 / 39916800.0, 1.0 / 3628800.0));
        var series = Vector.FusedMultiplyAdd(Vector.FusedMultiplyAdd(third, fourthPower, second), fourthPower, first);
        return Vector.FusedMultiplyAdd(series, square, x);
    }

    /// <summary>Returns r with <c>x = exponent * ln(2) + r</c>, between -ln(2)/2 and ln(2)/2.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> ReduceByLn2(Vector<double> x, out Vector<long> exponent)
    {
        var count = Round(x * (1.0 / 0.69314718055994530942), out exponent);
        return MultiplyAdd(count, -Ln2Rest, MultiplyAdd(count, -Ln2, x));
    }

    /// <summary>Returns the value times two to the power of the exponent, but not for a missing value.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> Scale(Vector<double> value, Vector<long> exponent)
    {
        return Vector.AsVectorDouble(Vector.AsVectorInt64(value) + (exponent << 52));
    }

    /// <summary>Returns m between about sqrt(1/2) and sqrt(2) with <c>x = 2^exponent * m</c>.</summary>
    /// <param name="x">The operand.</param>
    /// <param name="exponent">The exponent, a whole number.</param>
    /// <param name="isOrdinary">The result of <see cref="AreOrdinary"/>.</param>
    /// <remarks>
    /// The limits are common, also in the files of fdlibm and FreeBSD that this class follows. Those files split the number
    /// in several steps, and <see cref="SplitOrdinary"/> with a single subtraction. For zero, negative, infinite and missing
    /// numbers, m and the exponent are of no use, but finite.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> SplitForLog(Vector<double> x, out Vector<double> exponent, out bool isOrdinary)
    {
        isOrdinary = AreOrdinary(x);
        var correction = Vector<long>.Zero;
        if (!isOrdinary)
            x = EnlargeTiny(x, out correction);

        return SplitOrdinary(x, correction, out exponent);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> SplitOrdinary(Vector<double> x, Vector<long> correction, out Vector<double> exponent)
    {
        // The difference of the bits to those of the lower limit has the exponent in its upper 12 bits. The limit is only
        // about sqrt(1/2), because its lower 32 bits are zero.
        var bits = Vector.AsVectorInt64(x);
        var power = (bits - new Vector<long>(0x3fe6a09e00000000)) >> 52;
        var shift = new Vector<double>(RoundingShift);
        exponent = Vector.AsVectorDouble(power + correction + Vector.AsVectorInt64(shift)) - shift;
        return Vector.AsVectorDouble(bits - (power << 52));
    }

    /// <summary>Returns whether every x is positive, finite and not so tiny that a double holds fewer digits.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool AreOrdinary(Vector<double> x)
    {
        return Vector.GreaterThanOrEqualAll(x, new Vector<double>(SmallestOrdinary))
            && Vector.LessThanOrEqualAll(x, new Vector<double>(double.MaxValue));
    }

    /// <summary>Multiplies tiny numbers by 2^54, which makes them ordinary, and returns the correction of their exponent.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> EnlargeTiny(Vector<double> x, out Vector<long> correction)
    {
        var isTiny = Vector.LessThan(x, new Vector<double>(SmallestOrdinary));
        correction = Vector.ConditionalSelect(isTiny, new Vector<long>(-54), Vector<long>.Zero);
        return Vector.ConditionalSelect(isTiny, x * 18014398509481984.0, x);
    }

    /// <summary>Returns <c>log(1 + f) - f + f^2 / 2</c>.</summary>
    /// <remarks>Follows <c>k_log1p</c> in <c>k_log.h</c> of FreeBSD, with its constants <c>Lg1</c> to <c>Lg7</c>.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> LogRemainder(Vector<double> fraction, Vector<double> halfSquare)
    {
        var quotient = fraction / (fraction + new Vector<double>(2.0));
        var square = quotient * quotient;
        var fourthPower = square * square;
        var even = MultiplyAdd(fourthPower, 1.531383769920937332e-01, 2.222219843214978396e-01);
        even = MultiplyAdd(even, fourthPower, 3.999999999940941908e-01);
        var odd = MultiplyAdd(fourthPower, 1.479819860511658591e-01, 1.818357216161805012e-01);
        odd = MultiplyAdd(odd, fourthPower, 2.857142874366239149e-01);
        odd = MultiplyAdd(odd, fourthPower, 6.666666666666735130e-01);
        return quotient * (halfSquare + ((odd * square) + (even * fourthPower)));
    }

    /// <summary>Returns <c>log(x) / ln(b) = (log(m) / ln(b)) + (exponent * log_b(2))</c>.</summary>
    /// <remarks>The common part of <c>e_log2.c</c> and <c>e_log10.c</c> of FreeBSD. Every constant is the sum of two numbers.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> LogToBase(Vector<double> x, double inverse, double inverseRest, double logOfTwo, double logOfTwoRest)
    {
        var fraction = SplitForLog(x, out var exponent, out var isOrdinary) - Vector<double>.One;
        var halfSquare = fraction * fraction * 0.5;

        // Without its lower 32 bits, the product of the logarithm and the inverse is exact.
        var log = Vector.AsVectorDouble(Vector.AsVectorInt64(fraction - halfSquare) & new Vector<long>(-1L << 32));
        var logRest = fraction - log - halfSquare + LogRemainder(fraction, halfSquare);

        var ofFraction = log * inverse;
        var ofPower = exponent * logOfTwo;
        var rest = MultiplyAdd(exponent, logOfTwoRest, MultiplyAdd(logRest + log, inverseRest, logRest * inverse));
        var sum = ofPower + ofFraction;
        var result = rest + (ofPower - sum + ofFraction) + sum;
        return isOrdinary ? result : ReplaceSpecialLogs(x, result);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Vector<double> ReplaceSpecialLogs(Vector<double> x, Vector<double> result)
    {
        result = Vector.ConditionalSelect(Vector.GreaterThan(x, Vector<double>.Zero), result, new Vector<double>(double.NaN));
        result = Vector.ConditionalSelect(Vector.Equals(x, new Vector<double>(double.PositiveInfinity)), x, result);
        return Vector.ConditionalSelect(Vector.Equals(x, Vector<double>.Zero), new Vector<double>(double.NegativeInfinity), result);
    }

    /// <remarks>
    /// It is <c>exp(y * log(|x|))</c>. An error of the product becomes a relative error of the result, so the logarithm
    /// and the product consist of two numbers each.
    /// </remarks>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Vector<double> Pow(Vector<double> x, Vector<double> y)
    {
        var size = Vector.Abs(x);
        var log = LogWithRest(size, out var logRest, out var isOrdinary);
        if (!isOrdinary)
            log = ReplaceSpecialLogs(size, log);

        var product = Multiply(log, y, out var productRest);
        var result = ExpOfSum(product, productRest + (logRest * y));
        var hasOrdinaryOperands = isOrdinary && Vector.GreaterThanAll(x, Vector<double>.Zero) && AreWithin(y, double.MaxValue);
        return hasOrdinaryOperands ? result : ReplaceSpecialPowers(x, y, result);
    }

    /// <summary>Returns log(x) as the sum of the result and its rest.</summary>
    /// <remarks>
    /// With <c>x = 2^k * m</c>, log(x) is <c>k ln(2) + 2 atanh(s)</c>, where <c>s = (m - 1) / (m + 1)</c> is at most 0.172.
    /// The Taylor series <c>2s + 2/3 s^3 + 2/5 s^5 + ...</c> ends with the 25th power. Only its first two terms need a rest.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> LogWithRest(Vector<double> x, out Vector<double> rest, out bool isOrdinary)
    {
        var m = SplitForLog(x, out var exponent, out isOrdinary);
        var numerator = m - Vector<double>.One;
        var denominator = m + Vector<double>.One;
        var denominatorRest = m - (denominator - Vector<double>.One);
        var inverse = Vector<double>.One / denominator;
        var quotient = numerator * inverse;
        var quotientRest = inverse * (Vector.FusedMultiplyAdd(-quotient, denominator, numerator) - (quotient * denominatorRest));

        var square = Multiply(quotient, quotient, out var squareRest);
        squareRest += 2.0 * quotient * quotientRest;
        var fourthPower = square * square;
        var eighthPower = fourthPower * fourthPower;
        var first = MultiplyAdd(square, 2.0 / 11.0, 2.0 / 9.0);
        first = Vector.FusedMultiplyAdd(first, fourthPower, MultiplyAdd(square, 2.0 / 7.0, 2.0 / 5.0));
        var second = MultiplyAdd(square, 2.0 / 19.0, 2.0 / 17.0);
        second = Vector.FusedMultiplyAdd(second, fourthPower, MultiplyAdd(square, 2.0 / 15.0, 2.0 / 13.0));
        var third = MultiplyAdd(fourthPower, 2.0 / 25.0, MultiplyAdd(square, 2.0 / 23.0, 2.0 / 21.0));
        var series = Vector.FusedMultiplyAdd(Vector.FusedMultiplyAdd(third, eighthPower, second), eighthPower, first);

        // The terms from the third power on are s^3 * (2/3 + s^2 * series).
        const double twoThirds = 2.0 / 3.0;
        const double twoThirdsRest = 3.700743415417188e-17;
        var factor = MultiplyAdd(series, square, twoThirds);
        var factorRest = Vector.FusedMultiplyAdd(series, square, new Vector<double>(twoThirds) - factor);
        factorRest += MultiplyAdd(series, squareRest, twoThirdsRest);
        var cube = Multiply(square, quotient, out var cubeRest);
        cubeRest += Vector.FusedMultiplyAdd(square, quotientRest, squareRest * quotient);
        var tail = Multiply(cube, factor, out var tailRest);
        tailRest += Vector.FusedMultiplyAdd(cube, factorRest, cubeRest * factor);

        var sum = Add(exponent * Ln2, 2.0 * quotient, out var sumRest);
        var result = Add(sum, tail, out rest);
        rest += sumRest + MultiplyAdd(exponent, Ln2Rest, (2.0 * quotientRest) + tailRest);
        return result;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Vector<double> ReplaceSpecialPowers(Vector<double> x, Vector<double> y, Vector<double> result)
    {
        // A power of one and a zeroth power are one, also if the other operand is missing.
        var isOne = Vector.Equals(y, Vector<double>.Zero) | Vector.Equals(Vector.Abs(x), Vector<double>.One);
        result = Vector.ConditionalSelect(isOne, Vector<double>.One, result);

        // A negative number has no power with a fractional exponent, but zero and infinity keep their limits. An infinite
        // exponent counts as an even number.
        var isWhole = Vector.Equals(Vector.Floor(y), y);
        var isDefined = isWhole | Vector.Equals(x, Vector<double>.Zero) | Vector.Equals(x, new Vector<double>(double.NegativeInfinity));
        var ofNegative = Vector.ConditionalSelect(Vector.IsOddInteger(y), -result, result);
        ofNegative = Vector.ConditionalSelect(isDefined, ofNegative, new Vector<double>(double.NaN));
        return Vector.ConditionalSelect(Vector.IsNegative(x), ofNegative, result);
    }

    /// <summary>Returns sin(x + quarters * pi/2).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> SinOfSum(Vector<double> x, long quarters)
    {
        SinCosOfRemainder(x, out var sin, out var cos, out var quarter);
        quarter += new Vector<long>(quarters);
        var result = Vector.ConditionalSelect(IsOdd(quarter), cos, sin);

        // The third and the fourth quarter turn the sign, which is the highest bit.
        var sign = (quarter & new Vector<long>(2)) << 62;
        return Vector.AsVectorDouble(Vector.AsVectorInt64(result) ^ sign);
    }

    /// <summary>Returns sin(r) and cos(r) for <c>x = quarter * pi/2 + r</c>, where r is between -pi/4 and pi/4.</summary>
    /// <remarks>
    /// The sine follows <c>__kernel_sin</c> in <c>k_sin.c</c> of fdlibm, with its constants <c>S1</c> to <c>S6</c>. The cosine
    /// follows <c>__kernel_cos</c> in <c>k_cos.c</c> of FreeBSD, with its constants <c>C1</c> to <c>C6</c>, which are also
    /// those of <c>k_cos.c</c> of fdlibm.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void SinCosOfRemainder(Vector<double> x, out Vector<double> sin, out Vector<double> cos, out Vector<long> quarter)
    {
        var angle = ReduceByHalfPi(x, out var rest, out quarter);
        var square = angle * angle;
        var halfSquare = square * 0.5;

        var sinSeries = MultiplyAdd(square, 1.58969099521155010221e-10, -2.50507602534068634195e-08);
        sinSeries = MultiplyAdd(sinSeries, square, 2.75573137070700676789e-06);
        sinSeries = MultiplyAdd(sinSeries, square, -1.98412698298579493134e-04);
        sinSeries = MultiplyAdd(sinSeries, square, 8.33333333332248946124e-03);
        sinSeries = MultiplyAdd(sinSeries, square, -1.66666666666666324348e-01);
        sin = angle + Vector.FusedMultiplyAdd(sinSeries, square * angle, Vector.FusedMultiplyAdd(-halfSquare, rest, rest));
        // The sum loses the sign of a negative zero.
        sin = Vector.CopySign(sin, angle);

        var cosSeries = MultiplyAdd(square, -1.13596475577881948265e-11, 2.08757232129817482790e-09);
        cosSeries = MultiplyAdd(cosSeries, square, -2.75573143513906633035e-07);
        cosSeries = MultiplyAdd(cosSeries, square, 2.48015872894767294178e-05);
        cosSeries = MultiplyAdd(cosSeries, square, -1.38888888888741095749e-03);
        cosSeries = MultiplyAdd(cosSeries, square, 4.16666666666666019037e-02);
        var difference = Vector<double>.One - halfSquare;
        var differenceRest = Vector<double>.One - difference - halfSquare;
        cos = difference + (differenceRest + Vector.FusedMultiplyAdd(square * square, cosSeries, -(angle * rest)));
    }

    /// <summary>Returns r with <c>x = quarter * pi/2 + r</c>, between -pi/4 and pi/4, and its rest.</summary>
    /// <remarks>
    /// The three constants add up to pi/2. The first difference is exact, because it has no digits below the last ones of x
    /// and of the first constant, and it is small. If x is close to a multiple of pi/2, the digits of the other two decide.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> ReduceByHalfPi(Vector<double> x, out Vector<double> rest, out Vector<long> quarter)
    {
        const double halfPi = 1.5707963267948966;
        const double halfPiRest = 6.123233995736766e-17;
        const double halfPiSecondRest = -1.4973849048591698e-33;

        var count = Round(x * (1.0 / halfPi), out quarter);
        var difference = MultiplyAdd(count, -halfPi, x);
        var correction = Multiply(count, new Vector<double>(halfPiRest), out var correctionRest);
        var angle = difference - correction;
        rest = MultiplyAdd(count, -halfPiSecondRest, difference - angle - correction - correctionRest);
        return angle;
    }

    /// <summary>
    /// Lets <see cref="Math"/> calculate the finite angles beyond <see cref="LargestAngle"/>. The others keep their result.
    /// </summary>
    /// <remarks>
    /// Pass a lambda that calls the function, not the function itself: a delegate to <see cref="Math.Sin"/> took ten times as long.
    /// </remarks>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Vector<double> ReplaceLargeAngles(Vector<double> x, Vector<double> result, Func<double, double> scalar)
    {
        var size = Vector.Abs(x);
        var isLarge = Vector.GreaterThan(size, new Vector<double>(LargestAngle))
            & Vector.LessThanOrEqual(size, new Vector<double>(double.MaxValue));
        for (var i = 0; i < Vector<double>.Count; i++)
        {
            if (isLarge[i] != 0)
                result = result.WithElement(i, scalar(x[i]));
        }

        return result;
    }

    /// <summary>Returns the nearest whole number, also as an integer.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> Round(Vector<double> x, out Vector<long> integer)
    {
        // The sum has the integer in its lowest bits, and its other bits are those of the shift.
        var shift = new Vector<double>(RoundingShift);
        var sum = x + shift;
        integer = Vector.AsVectorInt64(sum) - Vector.AsVectorInt64(shift);
        return sum - shift;
    }

    /// <summary>Returns the smaller number, or NaN for NaN.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> Limit(Vector<double> x, double maximum)
    {
        return Vector.ConditionalSelect(Vector.GreaterThan(x, new Vector<double>(maximum)), new Vector<double>(maximum), x);
    }

    /// <summary>Whether no number is missing or larger than the limit, apart from its sign.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool AreWithin(Vector<double> x, double limit) => Vector.LessThanOrEqualAll(Vector.Abs(x), new Vector<double>(limit));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<long> IsOdd(Vector<long> value) => Vector.Equals(value & Vector<long>.One, Vector<long>.One);

    /// <summary>Returns the exact sum of two numbers. The first must be zero or have at least the size of the second.</summary>
    /// <remarks>
    /// Described by Dekker (1971), A floating-point technique for extending the available precision, Numerische Mathematik.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> Add(Vector<double> left, Vector<double> right, out Vector<double> rest)
    {
        var sum = left + right;
        rest = right - (sum - left);
        return sum;
    }

    /// <summary>Returns the exact product.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> Multiply(Vector<double> left, Vector<double> right, out Vector<double> rest)
    {
        var product = left * right;
        rest = Vector.FusedMultiplyAdd(left, right, -product);
        return product;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> MultiplyAdd(Vector<double> left, Vector<double> right, double addend)
    {
        return Vector.FusedMultiplyAdd(left, right, new Vector<double>(addend));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> MultiplyAdd(Vector<double> left, double right, Vector<double> addend)
    {
        return Vector.FusedMultiplyAdd(left, new Vector<double>(right), addend);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<double> MultiplyAdd(Vector<double> left, double right, double addend)
    {
        return Vector.FusedMultiplyAdd(left, new Vector<double>(right), new Vector<double>(addend));
    }
}
