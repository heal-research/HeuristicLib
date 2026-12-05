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
            var lower = minimum ?? searchSpace.Minimum;
            var upper = maximum ?? searchSpace.Maximum;
            BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(searchSpace.Length, lower, upper);

            // With lower <= upper, these two checks place both bounds inside the search space.
            if (!(lower >= searchSpace.Minimum).All())
            {
                throw new ArgumentException("The minimum must not be below the search space minimum.", nameof(minimum));
            }

            if (!(upper <= searchSpace.Maximum).All())
            {
                throw new ArgumentException("The maximum must not exceed the search space maximum.", nameof(maximum));
            }

            return random.NextRealVectorUniform(lower, upper, searchSpace.Length);
        }

        public RealVector NextRealVectorNormal(BoundedRealVectorSearchSpace searchSpace, RealVector means, RealVector sigmas) =>
            RealVector.Clamp(random.NextRealVectorNormal(means, sigmas, searchSpace.Length), searchSpace.Minimum, searchSpace.Maximum);
    }
}
