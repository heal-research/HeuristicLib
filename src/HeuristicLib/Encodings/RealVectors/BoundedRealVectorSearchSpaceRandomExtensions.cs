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
            var violation = FindUniformBoundsViolation(searchSpace, minimum, maximum);
            if (violation is not null)
            {
                throw violation;
            }

            return random.NextRealVectorUniform(minimum ?? searchSpace.Minimum, maximum ?? searchSpace.Maximum, searchSpace.Length);
        }

        public RealVector NextRealVectorNormal(BoundedRealVectorSearchSpace searchSpace, RealVector means, RealVector sigmas) =>
            RealVector.Clamp(random.NextRealVectorNormal(means, sigmas, searchSpace.Length), searchSpace.Minimum, searchSpace.Maximum);
    }

    // The rule for uniform sampling: the effective bounds are valid finite bounds and any override lies inside the search
    // space bounds. Returns null when it holds.
    internal static ArgumentException? FindUniformBoundsViolation(BoundedRealVectorSearchSpace searchSpace, RealVector? minimum, RealVector? maximum)
    {
        var violation = BoundedRealVectorSearchSpace.FindBoundsViolation(searchSpace.Length, minimum ?? searchSpace.Minimum, maximum ?? searchSpace.Maximum, requireFinite: true);
        if (violation is not null)
        {
            return violation;
        }

        // With minimum <= maximum, these two checks place both bounds inside the search space. A bound taken from the
        // search space needs no check.
        if (minimum is not null && !IsAtLeast(minimum, searchSpace.Minimum, searchSpace.Length))
        {
            return new ArgumentException("The minimum must not be below the search space minimum.", nameof(minimum));
        }

        if (maximum is not null && !IsAtLeast(searchSpace.Maximum, maximum, searchSpace.Length))
        {
            return new ArgumentException("The maximum must not exceed the search space maximum.", nameof(maximum));
        }

        return null;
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
