using HEAL.HeuristicLib.Encodings.Vectors;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

public static class RealVectorRandomExtensions
{
    extension(IRandomNumberGenerator random)
    {
        public RealVector NextRealVectorUniform(RealVector minimum, RealVector maximum, int length)
        {
            if (!Vector.AreBroadcastableTo(length, minimum, maximum))
                throw new ArgumentException("Vectors must be compatible for broadcasting.");

            var result = new double[length];
            for (var i = 0; i < length; i++)
            {
                var low = minimum.BroadcastAt(i);
                var high = maximum.BroadcastAt(i);
                result[i] = random.NextDouble(low, high);
            }

            return RealVector.FromOwnedArray(result);
        }

        public RealVector NextRealVectorNormal(RealVector mean, RealVector std, int length)
        {
            if (!Vector.AreBroadcastableTo(length, mean, std))
                throw new ArgumentException("Vectors must be compatible for broadcasting.");

            var result = new double[length];
            for (var i = 0; i < length; i++)
            {
                var mu = mean.BroadcastAt(i);
                var sigma = std.BroadcastAt(i);
                result[i] = random.NextNormal(mu, sigma);
            }

            return RealVector.FromOwnedArray(result);
        }
    }
}
