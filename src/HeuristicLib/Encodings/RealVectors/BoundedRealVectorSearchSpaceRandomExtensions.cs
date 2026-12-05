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

            // With lower <= upper, these two checks place both bounds inside the search space. A bound taken from the
            // search space needs no check.
            if (minimum is not null && !IsAtLeast(minimum, searchSpace.Minimum, searchSpace.Length))
            {
                throw new ArgumentException("The minimum must not be below the search space minimum.", nameof(minimum));
            }

            if (maximum is not null && !IsAtLeast(searchSpace.Maximum, maximum, searchSpace.Length))
            {
                throw new ArgumentException("The maximum must not exceed the search space maximum.", nameof(maximum));
            }

            return random.NextRealVectorUniform(lower, upper, searchSpace.Length);
        }

        public RealVector NextRealVectorNormal(BoundedRealVectorSearchSpace searchSpace, RealVector means, RealVector sigmas) =>
            RealVector.Clamp(random.NextRealVectorNormal(means, sigmas, searchSpace.Length), searchSpace.Minimum, searchSpace.Maximum);
    }

    // Compares broadcast bounds of length one or length element by element without allocating.
    private static bool IsAtLeast(RealVector values, RealVector bounds, int length)
    {
        for (var i = 0; i < length; i++)
        {
            if (!(values[values.Count == 1 ? 0 : i] >= bounds[bounds.Count == 1 ? 0 : i]))
            {
                return false;
            }
        }

        return true;
    }
}
