using HEAL.HeuristicLib.Encodings.RealVectors;

namespace HEAL.HeuristicLib.Problems.TestFunctions.BBoB;

// The transformations that turn the raw BBOB functions into instances, ported from COCO's transform_vars_* and
// transform_obj_* functions. Shifts and scalings use the operators of RealVector.
public static partial class BBoBSuite
{
    extension(RealVector x)
    {
        /// <summary>The product of <paramref name="rotation"/> and the vector.</summary>
        private RealVector Rotate(double[][] rotation)
        {
            var result = new double[x.Count];
            for (var i = 0; i < result.Length; i++)
            {
                var row = rotation[i];
                for (var j = 0; j < row.Length; j++)
                {
                    result[i] += row[j] * x[j];
                }
            }

            return RealVector.FromOwnedArray(result);
        }

        /// <summary>The oscillation T_osz, applied to each coordinate.</summary>
        private RealVector Oscillate()
        {
            var result = new double[x.Count];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = OscillateValue(x[i]);
            }

            return RealVector.FromOwnedArray(result);
        }

        /// <summary>The asymmetry T_asy, which changes only positive coordinates.</summary>
        private RealVector Asymmetrize(double beta)
        {
            var result = new double[x.Count];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = x[i] > 0.0
                    ? Math.Pow(x[i], 1.0 + (beta * i / (x.Count - 1.0) * Math.Sqrt(x[i])))
                    : x[i];
            }

            return RealVector.FromOwnedArray(result);
        }

        /// <summary>Multiplies the positive coordinates at even zero-based indices by 10, as f4 does.</summary>
        private RealVector SteepenPositiveEvenCoordinates()
        {
            var result = new double[x.Count];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = i % 2 == 0 && x[i] > 0.0 ? 10.0 * x[i] : x[i];
            }

            return RealVector.FromOwnedArray(result);
        }

        /// <summary>
        /// Adds a quarter of each coordinate's predecessor, measured from <paramref name="center"/>, as f20 does.
        /// </summary>
        private RealVector CoupleWithPredecessor(double center)
        {
            var result = new double[x.Count];
            result[0] = x[0];
            for (var i = 1; i < result.Length; i++)
            {
                result[i] = x[i] + (0.25 * (x[i - 1] - center));
            }

            return RealVector.FromOwnedArray(result);
        }

        /// <summary>The squared distance to the domain [-5, 5]^n.</summary>
        private double BoundaryPenalty()
        {
            var penalty = 0.0;
            foreach (var value in x)
            {
                var excess = Math.Abs(value) - 5.0;
                if (excess > 0.0)
                {
                    penalty += excess * excess;
                }
            }

            return penalty;
        }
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
