using HEAL.HeuristicLib.Encodings.Vectors;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

internal static class RealVectorOperatorValidation
{
    internal static void FiniteBounds(int length, RealVector minimum, RealVector maximum)
    {
        Bounds(length, minimum, maximum);
        if (minimum.Any(value => !double.IsFinite(value)) || maximum.Any(value => !double.IsFinite(value)))
            throw new ArgumentException("Bounds must be finite.");
    }

    internal static void Bounds(int length, RealVector minimum, RealVector maximum)
    {
        if (!Vector.AreBroadcastableTo(length, minimum, maximum))
            throw new ArgumentException("Bounds must each have length 1 or match the candidate length.");
        if (minimum.Any(double.IsNaN) || maximum.Any(double.IsNaN))
            throw new ArgumentException("Bounds must not be NaN.");
        if (minimum.Count == 1 && maximum.Count == 1 && minimum[0] > maximum[0])
            throw new ArgumentException("Minimum must not exceed maximum.");
        for (var i = 0; i < length; i++)
        {
            var lower = minimum[minimum.Count == 1 ? 0 : i];
            var upper = maximum[maximum.Count == 1 ? 0 : i];
            if (lower > upper)
                throw new ArgumentException("Minimum must not exceed maximum.");
        }
    }

    internal static void Nonnegative(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(parameterName, "Value must be finite and nonnegative.");
    }

    internal static double Interpolate(double lower, double upper, double weight) =>
        Math.Clamp((1 - weight) * lower + weight * upper, lower, upper);
}
