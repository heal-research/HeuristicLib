using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

public static class BoundedRealVectorSearchSpaceRandomExtensions
{
    extension(IRandomNumberGenerator random)
    {
        /// <summary>
        /// Draws a vector uniformly within the search space bounds, or within overriding bounds that lie inside them.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// The effective bounds are not valid finite bounds for the search space length, or an override reaches outside
        /// the search space bounds.
        /// </exception>
        public RealVector NextRealVectorUniform(BoundedRealVectorSearchSpace searchSpace, RealVector? minimum = null, RealVector? maximum = null)
        {
            if (searchSpace.FindSamplingBoundsViolation(minimum, maximum) is (var message, var paramName))
            {
                throw new ArgumentException(message, paramName);
            }

            return random.NextRealVectorUniform(minimum ?? searchSpace.Minimum, maximum ?? searchSpace.Maximum, searchSpace.Length);
        }

        public RealVector NextRealVectorNormal(BoundedRealVectorSearchSpace searchSpace, RealVector means, RealVector sigmas) =>
            RealVector.Clamp(random.NextRealVectorNormal(means, sigmas, searchSpace.Length), searchSpace.Minimum, searchSpace.Maximum);
    }
}
