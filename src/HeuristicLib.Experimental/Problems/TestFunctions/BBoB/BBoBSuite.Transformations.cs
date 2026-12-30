using System.Numerics.Tensors;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.TestFunctions.BBoB;

// The transformations that turn the raw BBOB functions into instances, ported from COCO's transform_vars_* and
// transform_obj_* functions.
public static partial class BBoBSuite
{
    private static void Subtract(RealVector x, ReadOnlySpan<double> shift, Span<double> destination)
    {
        for (var i = 0; i < destination.Length; i++)
            destination[i] = x[i] - shift[i];
    }

    private static void CopyToSpan(RealVector x, Span<double> destination)
    {
        for (var i = 0; i < destination.Length; i++)
            destination[i] = x[i];
    }

    private static void Rotate(ReadOnlySpan<double> source, double[][] rotation, Span<double> destination)
    {
        // Keep sequential summation order so rotated functions remain bit-identical to COCO/main (dimension <= 44).
        for (var i = 0; i < destination.Length; i++)
        {
            var row = rotation[i];
            var sum = 0.0;
            for (var j = 0; j < source.Length; j++)
                sum += row[j] * source[j];
            destination[i] = sum;
        }
    }

    private static void MultiplyInPlace(Span<double> values, ReadOnlySpan<double> factors)
    {
        TensorPrimitives.Multiply(values, factors, values);
    }

    private static void ScaleAndAddInPlace(Span<double> values, double factor, double offset)
    {
        for (var i = 0; i < values.Length; i++)
            values[i] = (factor * values[i]) + offset;
    }

    /// <summary>The oscillation T_osz, applied in place to each coordinate.</summary>
    private static void OscillateInPlace(Span<double> values)
    {
        for (var i = 0; i < values.Length; i++)
            values[i] = OscillateValue(values[i]);
    }

    /// <summary>The asymmetry T_asy, which changes only positive coordinates, applied in place.</summary>
    private static void AsymmetrizeInPlace(Span<double> values, double beta)
    {
        var denominator = values.Length - 1.0;
        for (var i = 0; i < values.Length; i++)
        {
            var value = values[i];
            if (value > 0.0)
                values[i] = Math.Pow(value, 1.0 + (beta * i / denominator * Math.Sqrt(value)));
        }
    }

    /// <summary>Multiplies the positive coordinates at even zero-based indices by 10, as f4 does.</summary>
    private static void SteepenPositiveEvenCoordinatesInPlace(Span<double> values)
    {
        for (var i = 0; i < values.Length; i += 2)
        {
            if (values[i] > 0.0)
                values[i] *= 10.0;
        }
    }

    /// <summary>
    /// Adds a quarter of each coordinate's predecessor, measured from <paramref name="center"/>, as f20 does.
    /// </summary>
    private static void CoupleWithPredecessor(ReadOnlySpan<double> source, double center, Span<double> destination)
    {
        destination[0] = source[0];
        for (var i = 1; i < destination.Length; i++)
            destination[i] = source[i] + (0.25 * (source[i - 1] - center));
    }

    /// <summary>The squared distance to the domain [-5, 5]^n.</summary>
    private static double BoundaryPenalty(RealVector x)
    {
        var penalty = 0.0;
        for (var i = 0; i < x.Count; i++)
        {
            var excess = Math.Abs(x[i]) - 5.0;
            if (excess > 0.0)
                penalty += excess * excess;
        }

        return penalty;
    }

    /// <summary>The oscillation T_osz of one number, which f6 also applies to its function value.</summary>
    private static double OscillateValue(double value)
    {
        const double alpha = 0.1;

        if (value > 0.0)
        {
            var log = Math.Log(value) / alpha;
            return Math.Pow(Math.Exp(log + (0.49 * (Math.Sin(log) + Math.Sin(0.79 * log)))), alpha);
        }

        if (value < 0.0)
        {
            var log = Math.Log(-value) / alpha;
            return -Math.Pow(Math.Exp(log + (0.49 * (Math.Sin(0.55 * log) + Math.Sin(0.31 * log)))), alpha);
        }

        return value;
    }
}
