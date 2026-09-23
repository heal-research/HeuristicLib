using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

internal static class PolynomialDisplacementMutation
{
    internal static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, double contiguity, double maximumManipulation, bool allPositions)
    {
        RealVectorOperatorValidation.Nonnegative(contiguity, nameof(contiguity));
        RealVectorOperatorValidation.Nonnegative(maximumManipulation, nameof(maximumManipulation));
        RealVectorOperatorValidation.FiniteBounds(candidate.Count, minimum, maximum);
        if (candidate.Count == 0)
            return candidate;

        var result = candidate.ToArray();
        var start = allPositions ? 0 : random.NextInt(candidate.Count);
        var end = allPositions ? candidate.Count : start + 1;
        for (var i = start; i < end; i++)
        {
            var draw = random.NextDouble();
            var exponent = 1 / (contiguity + 1);
            var delta = draw < 0.5 ? Math.Pow(2 * draw, exponent) - 1 : 1 - Math.Pow(2 * (1 - draw), exponent);
            result[i] = Math.Clamp(result[i] + delta * maximumManipulation, minimum[minimum.Count == 1 ? 0 : i], maximum[maximum.Count == 1 ? 0 : i]);
        }

        return RealVector.FromOwnedArray(result);
    }
}
