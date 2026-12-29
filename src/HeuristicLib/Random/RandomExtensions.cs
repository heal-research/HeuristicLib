using System.Collections;

namespace HEAL.HeuristicLib;

public static class RandomExtensions
{
    extension(IRandomNumberGenerator random)
    {
        public int NextInt(int high, bool inclusiveHigh = false) => random.NextInt(0, high, inclusiveHigh);

        /// <summary>
        /// Samples an integer uniformly from <c>[low, high)</c>, or from <c>[low, high]</c> when
        /// <paramref name="inclusiveHigh"/> is set.
        /// </summary>
        /// <remarks>
        /// When <paramref name="high"/> is at most <paramref name="low"/>, returns <paramref name="low"/> without a random
        /// draw. Otherwise one <see cref="IRandomNumberGenerator.NextDouble"/> draw is scaled to the range. Its 2^53 equally
        /// likely values divide evenly only for power-of-two ranges, and rounding the scaled draw can move each boundary
        /// between two integers by less than one of those values. Each integer's probability therefore differs from uniform
        /// by a relative error of less than twice the range size divided by 2^53.
        /// </remarks>
        public int NextInt(int low, int high, bool inclusiveHigh = false)
        {
            if (high <= low)
                return low;

            var range = (long)high - low + (inclusiveHigh ? 1L : 0L);
            return (int)(low + (long)(random.NextDouble() * range));
        }

        /// <summary>Draws two distinct positions in <c>[0, length)</c>, uniformly over all ordered pairs.</summary>
        public (int First, int Second) NextDistinctPair(int length)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(length, 2);

            var first = random.NextInt(length);
            var second = random.NextInt(length - 1);
            if (second >= first)
                second++;

            return (first, second);
        }

        /// <summary>
        /// Draws an inclusive segment of at least two positions in <c>[0, length)</c>, uniformly over all such segments.
        /// </summary>
        public (int Start, int End) NextSegment(int length)
        {
            var (first, second) = random.NextDistinctPair(length);
            return first < second ? (first, second) : (second, first);
        }

        public bool NextBool(double probability = 0.5) => random.NextDouble() < probability;

        public bool[] NextBools(int length, double probability = 0.5)
        {
            var values = new bool[length];
            random.NextBools(values, probability);

            return values;
        }

        public void NextBools(Span<bool> destination, double probability = 0.5)
        {
            for (var i = 0; i < destination.Length; i++)
            {
                destination[i] = random.NextBool(probability);
            }
        }

        /// <summary>Samples a byte uniformly from all byte values.</summary>
        /// <remarks>Each byte takes one <see cref="IRandomNumberGenerator.NextDouble"/> draw, like a ranged integer.</remarks>
        public byte NextByte() => (byte)random.NextInt(byte.MaxValue, inclusiveHigh: true);

        /// <summary>Samples <paramref name="length"/> bytes, each as <see cref="NextByte"/> does.</summary>
        public byte[] NextBytes(int length)
        {
            var values = new byte[length];
            random.NextBytes(values);

            return values;
        }

        /// <summary>Fills <paramref name="destination"/> with bytes, each sampled as <see cref="NextByte"/> does.</summary>
        public void NextBytes(Span<byte> destination)
        {
            for (var i = 0; i < destination.Length; i++)
            {
                destination[i] = random.NextByte();
            }
        }

        /// <summary>
        /// Draws the positions of a vector of <paramref name="length"/> that a position-based operator changes, in
        /// ascending order.
        /// </summary>
        /// <remarks>
        /// A count <c>k</c> selects exactly <c>min(k, length)</c> distinct positions, uniformly among all subsets of that
        /// size, so a negative count selects none. A fraction <c>p</c> selects each position independently with
        /// probability <c>p</c>, following the threshold-rate semantics of the developer guidelines: <c>p</c> at least
        /// one selects every position, and <c>p</c> at most zero or <c>NaN</c> none. Selecting every position or none
        /// draws no randomness. The positions are drawn lazily, as they are enumerated.
        /// </remarks>
        internal PositionsEnumerable NextPositions(CountOrFraction positions, int length)
        {
            return new(random, positions, length);
        }

        /// <summary>Samples a value uniformly between <paramref name="low"/> and <paramref name="high"/>.</summary>
        /// <remarks>
        /// When <paramref name="high"/> is at most <paramref name="low"/>, returns <paramref name="low"/> without a
        /// random draw. A range wider than <see cref="double.MaxValue"/> is still sampled within its bounds. A
        /// <see cref="double.NaN"/> bound propagates <see cref="double.NaN"/> and infinite bounds follow IEEE arithmetic.
        /// </remarks>
        public double NextDouble(double low, double high)
        {
            if (high <= low)
                return low;

            return ScaleToRange(random.NextDouble(), low, high);
        }

        public double NextNormal(double mu = 0, double sigma = 1)
        {
            double u;
            double s;
            do
            {
                u = (random.NextDouble() * 2) - 1;
                var v = (random.NextDouble() * 2) - 1;
                s = (u * u) + (v * v);
            } while (s is > 1 or 0);

            s = Math.Sqrt(-2.0 * Math.Log(s) / s);
            return mu + (sigma * u * s);
        }

        public double[] NextNormals(int length, double mu = 0, double sigma = 1)
        {
            var values = new double[length];
            random.NextNormals(values, mu, sigma);

            return values;
        }

        public void NextNormals(Span<double> destination, double mu = 0, double sigma = 1)
        {
            for (var i = 0; i < destination.Length; i++)
            {
                destination[i] = random.NextNormal(mu, sigma);
            }
        }

        public double[] NextDoubles(int length)
        {
            var values = new double[length];
            random.NextDoubles(values);

            return values;
        }

        public void NextDoubles(Span<double> destination)
        {
            for (var i = 0; i < destination.Length; i++)
            {
                destination[i] = random.NextDouble();
            }
        }

        public double[] NextDoubles(int length, double low, double high)
        {
            var values = new double[length];
            random.NextDoubles(values, low, high);

            return values;
        }

        public void NextDoubles(Span<double> destination, double low, double high)
        {
            if (high <= low)
            {
                destination.Fill(low);
                return;
            }

            var width = high - low;
            var useInterpolation = double.IsPositiveInfinity(width) && double.IsFinite(low) && double.IsFinite(high);
            if (useInterpolation)
            {
                for (var i = 0; i < destination.Length; i++)
                {
                    var fraction = random.NextDouble();
                    destination[i] = Math.Clamp((1 - fraction) * low + fraction * high, low, high);
                }
            }
            else
            {
                for (var i = 0; i < destination.Length; i++)
                    destination[i] = Math.Clamp(random.NextDouble() * width + low, low, high);
            }
        }

        public int[] NextInts(int length, int high, bool inclusiveHigh = false) =>
            random.NextInts(length, 0, high, inclusiveHigh);

        public void NextInts(Span<int> destination, int high, bool inclusiveHigh = false) =>
            random.NextInts(destination, 0, high, inclusiveHigh);

        public int[] NextInts(int length, int low, int high, bool inclusiveHigh = false)
        {
            var values = new int[length];
            random.NextInts(values, low, high, inclusiveHigh);

            return values;
        }

        public void NextInts(Span<int> destination, int low, int high, bool inclusiveHigh = false)
        {
            if (high <= low)
            {
                destination.Fill(low);
                return;
            }

            var range = (long)high - low + (inclusiveHigh ? 1L : 0L);
            for (var i = 0; i < destination.Length; i++)
            {
                destination[i] = (int)(low + (long)(random.NextDouble() * range));
            }
        }
    }

    // Maps a draw from [0, 1) onto [low, high], and to low when high is at most low. A width that overflows, for bounds
    // of opposite sign near the double limits, is interpolated between the bounds instead, so the result stays finite.
    // Rounding never leaves the range. Callers that need one draw per value, even for a collapsed range, draw themselves.
    internal static double ScaleToRange(double fraction, double low, double high)
    {
        if (high <= low)
            return low;

        var width = high - low;
        var value = double.IsPositiveInfinity(width) && double.IsFinite(low) && double.IsFinite(high)
            ? (1 - fraction) * low + fraction * high
            : fraction * width + low;
        return Math.Clamp(value, low, high);
    }

    internal readonly struct PositionsEnumerable(IRandomNumberGenerator random, CountOrFraction positions, int length) : IEnumerable<int>
    {
        public PositionsEnumerator GetEnumerator() => new(random, positions, length);

        IEnumerator<int> IEnumerable<int>.GetEnumerator() => new PositionsEnumerator(random, positions, length);

        IEnumerator IEnumerable.GetEnumerator() => new PositionsEnumerator(random, positions, length);
    }

    internal struct PositionsEnumerator : IEnumerator<int>
    {
        private readonly IRandomNumberGenerator random;
        private readonly int length;
        private readonly double probability;
        private readonly bool isFraction;
        private int position;
        private int remaining;

        internal PositionsEnumerator(IRandomNumberGenerator random, CountOrFraction positions, int length)
        {
            this.random = random;
            this.length = length;
            if (positions.Fraction is double p)
            {
                isFraction = true;
                probability = p;
                position = 0;
                remaining = 0;
            }
            else
            {
                isFraction = false;
                probability = 0;
                position = 0;
                remaining = Math.Clamp(positions.Count.GetValueOrDefault(), 0, length);
            }

            Current = 0;
        }

        public int Current { get; private set; }
        readonly object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (isFraction)
            {
                if (!(probability > 0))
                    return false;

                while (position < length)
                {
                    var index = position++;
                    if (probability >= 1 || random.NextBool(probability))
                    {
                        Current = index;
                        return true;
                    }
                }

                return false;
            }

            // Selection sampling: position i is taken with probability remaining / (length - i), which gives every
            // subset of the requested size the same probability. The last remaining position is drawn directly.
            while (remaining > 0)
            {
                var left = length - position;
                if (remaining == 1 && left > 1)
                {
                    remaining = 0;
                    Current = random.NextInt(position, length);
                    return true;
                }

                var index = position++;
                if (remaining == left || random.NextInt(left) < remaining)
                {
                    remaining--;
                    Current = index;
                    return true;
                }
            }

            return false;
        }

        public readonly void Reset() => throw new NotSupportedException();
        public readonly void Dispose() { }
    }
}
