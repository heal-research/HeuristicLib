using HEAL.HeuristicLib.Encodings.Vectors;

namespace HEAL.HeuristicLib.Encodings.IntegerVectors;

internal static class IntegerVectorOperatorValidation
{
    internal static void Bounds(int length, IntegerVector minimum, IntegerVector maximum)
    {
        if (!Vector.AreBroadcastableTo(length, minimum, maximum))
            throw new ArgumentException("Bounds must each have length 1 or match the candidate length.");
        var dimensions = length == 0 && minimum.Count == 1 && maximum.Count == 1 ? 1 : length;
        for (var i = 0; i < dimensions; i++)
        {
            if (minimum[minimum.Count == 1 ? 0 : i] > maximum[maximum.Count == 1 ? 0 : i])
                throw new ArgumentException("Minimum must not exceed maximum.");
        }
    }

}
