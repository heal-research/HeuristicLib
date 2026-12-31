using System.Numerics.Tensors;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>Functions and derivatives of operations that need more than one line in the <see cref="OperationCatalog"/>.</summary>
internal static class NumericFunctions
{
    private const double Ln2 = 0.69314718055994530942;

#pragma warning disable S1244 // these comparisons mean the exact value
    /// <summary>Returns -1, 0 or 1, and NaN for NaN, for which <see cref="Math.Sign(double)"/> throws.</summary>
    internal static double Sign(double value)
    {
        if (value > 0.0)
            return 1.0;
        if (value < 0.0)
            return -1.0;

        return value == 0.0 ? 0.0 : value;
    }

    /// <summary>Divides and rounds down.</summary>
    /// <remarks>
    /// Rounding down x / y is not enough, because the quotient is already rounded: 1 / 0.1 gives 10, but 0.1 is slightly
    /// more than a tenth and fits only 9 times. The remainder is exact, so the quotient without it is close to an integer.
    /// </remarks>
    internal static double FloorDivide(double dividend, double divisor)
    {
        if (divisor == 0.0)
            return dividend / divisor;

        var remainder = dividend % divisor;
        var quotient = (dividend - remainder) / divisor;
        if (remainder != 0.0 && remainder < 0.0 != divisor < 0.0)
            quotient -= 1.0;
        if (quotient == 0.0)
            return Math.CopySign(0.0, dividend / divisor);

        var floor = Math.Floor(quotient);
        return quotient - floor > 0.5 ? floor + 1.0 : floor;
    }

    /// <summary>Returns the remainder with the sign of the divisor.</summary>
    internal static double Remainder(double dividend, double divisor)
    {
        var remainder = dividend % divisor;
        if (remainder == 0.0)
            return Math.CopySign(0.0, divisor);

        return remainder < 0.0 != divisor < 0.0 ? remainder + divisor : remainder;
    }

    /// <summary>Returns exp(x) - 1.</summary>
    /// <remarks>
    /// The difference loses the digits of a small x when the exponential is rounded. The logarithm of the rounded
    /// exponential contains the same error, so the factor corrects it (Kahan, in N. J. Higham, Accuracy and Stability of
    /// Numerical Algorithms, 2nd edition, section 1.14.1). <see cref="double.ExpM1"/> calculates only the difference.
    /// </remarks>
    internal static double Expm1(double x)
    {
        var exponential = Math.Exp(x);
        if (exponential == 1.0)
            return x;

        var difference = exponential - 1.0;
        return difference == -1.0 || double.IsInfinity(exponential) ? difference : difference * (x / Math.Log(exponential));
    }

    /// <summary>Returns log(1 + x).</summary>
    /// <remarks>
    /// It corrects the rounded sum as <see cref="Expm1"/> does (Kahan, in D. Goldberg, What Every Computer Scientist Should
    /// Know About Floating-Point Arithmetic, theorem 4). <see cref="double.LogP1"/> calculates only the logarithm of the sum.
    /// </remarks>
    internal static double Log1p(double x)
    {
        var sum = 1.0 + x;
        return sum == 1.0 || double.IsPositiveInfinity(sum) ? x : Math.Log(sum) * (x / (sum - 1.0));
    }

    /// <summary>Returns log(exp(x) + exp(y)).</summary>
    internal static double LogAddExp(double x, double y)
    {
        // Two equal infinities have no difference.
        return x == y ? x + Ln2 : Math.Max(x, y) + Log1p(Math.Exp(-Math.Abs(x - y)));
    }

    /// <summary>Returns log2(2^x + 2^y).</summary>
    internal static double LogAddExp2(double x, double y)
    {
        return x == y ? x + 1.0 : Math.Max(x, y) + (Log1p(Math.Pow(2.0, -Math.Abs(x - y))) / Ln2);
    }

    internal static (double Left, double Right) DifferentiateAtan2(double y, double x, double result)
    {
        var length = double.Hypot(x, y);
        return (x / length / length, -y / length / length);
    }

    internal static (double Left, double Right) DifferentiateHypot(double x, double y, double result)
    {
        return (DifferentiateLength(x, result), DifferentiateLength(y, result));
    }

    /// <summary>Differentiates a length, the root of a sum of squares, by one of its coordinates.</summary>
    /// <remarks>A length of zero has no derivative. Zero is one of its subgradients, as for the absolute value.</remarks>
    internal static double DifferentiateLength(double coordinate, double length) => length == 0.0 ? 0.0 : coordinate / length;

    internal static (double Left, double Right) DifferentiateMinimum(double x, double y)
    {
        if (x < y)
            return (1.0, 0.0);

        return x > y ? (0.0, 1.0) : (0.5, 0.5);
    }

    /// <param name="value">The element by which to differentiate.</param>
    /// <param name="extreme">The smallest or largest element.</param>
    /// <param name="ties">How many elements are equal to it. They share the derivative.</param>
    internal static double DifferentiateExtreme(double value, double extreme, double ties) => value.Equals(extreme) ? 1.0 / ties : 0.0;

    /// <param name="factor">The factor by which to differentiate.</param>
    /// <param name="product">The product of all factors.</param>
    /// <param name="othersOfZero">The result of <see cref="MultiplyOthersOfZero"/>.</param>
    internal static double DifferentiateProduct(double factor, double product, double othersOfZero)
    {
        if (product != 0.0)
            return product / factor;

        return factor == 0.0 ? othersOfZero : 0.0;
    }

    /// <summary>Returns the product of the elements that are not zero if exactly one is zero, and otherwise 0.</summary>
    internal static double MultiplyOthersOfZero(ReadOnlySpan<double> values, double product)
    {
        if (product != 0.0 || values.Count(0.0) != 1)
            return 0.0;

        var others = 1.0;
        foreach (var value in values)
            others *= value == 0.0 ? 1.0 : value;

        return others;
    }
#pragma warning restore S1244

    /// <summary>Returns the position of the first element that equals <paramref name="extreme"/>, also for NaN.</summary>
    internal static double IndexOf(ReadOnlySpan<double> values, double extreme) => values.IndexOf(extreme);

    internal static double Variance(ReadOnlySpan<double> values) => DescriptiveStatistics.MeanVariance(values).PopulationVariance;

    internal static void DifferentiateDot(
        double upstream, ReadOnlySpan<double> left, ReadOnlySpan<double> right, double result, Span<double> leftAdjoints, Span<double> rightAdjoints)
    {
        if (!leftAdjoints.IsEmpty)
            TensorPrimitives.MultiplyAdd(right, upstream, leftAdjoints, leftAdjoints);
        if (!rightAdjoints.IsEmpty)
            TensorPrimitives.MultiplyAdd(left, upstream, rightAdjoints, rightAdjoints);
    }
}
