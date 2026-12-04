using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Random;

public static class RandomEnumerable
{
    extension(IRandomNumberGenerator generator)
    {
        // algorithm taken from programming pearls page 127
        // IMPORTANT because IEnumerables with yield are used the seed must be specified to return always
        // the same sequence of numbers without caching the values.
        public IEnumerable<int> SampleRandomNumbers(int start, int end, int count)
        {
            var remaining = end - start;
            for (var i = start; i < end && count > 0; i++)
            {
                var probability = generator.NextDouble();
                if (probability < (double)count / remaining)
                {
                    count--;
                    yield return i;
                }

                remaining--;
            }
        }
    }

    /// <param name="source">The sequence of elements.</param>
    /// <typeparam name="T">The type of the items to be selected.</typeparam>
    extension<T>(IEnumerable<T> source)
    {
        /// <summary>
        ///   Chooses one element from a sequence giving each element an equal chance.
        /// </summary>
        /// <remarks>
        ///   Runtime complexity is O(1) for sequences that are of type <see cref="IList{T}" /> and
        ///   O(N) for all others.
        /// </remarks>
        /// <exception cref="ArgumentException">If the sequence is empty.</exception>
        /// <param name="random">The random number generator to use, its NextDouble() method must produce values in the range [0;1)</param>
        /// <returns>An element that has been chosen randomly from the sequence.</returns>
        public T SampleRandom(IRandomNumberGenerator random) => source.SampleRandom(random, 1).First();

        /// <summary>
        ///   Chooses <paramref name="count" /> elements from a sequence with repetition with equal chances for each element.
        /// </summary>
        /// <remarks>
        ///   Runtime complexity is O(count) for sequences that are <see cref="IList{T}" /> and
        ///   O(N * count) for all other. No exception is thrown if the sequence is empty.
        ///   The method is online.
        /// </remarks>
        /// <param name="random">The random number generator to use, its NextDouble() method must produce values in the range [0;1)</param>
        /// <param name="count">The number of items to be selected.</param>
        /// <returns>A sequence of elements that have been chosen randomly.</returns>
        public IEnumerable<T> SampleRandom(IRandomNumberGenerator random, int count)
        {
            if (source is IList<T> listSource)
            {
                while (count > 0)
                {
                    yield return listSource[random.NextInt(listSource.Count)];
                    count--;
                }
            }
            else
            {
                while (count > 0)
                {
                    using var enumerator = source.GetEnumerator();
                    enumerator.MoveNext();
                    var selectedItem = enumerator.Current;
                    var counter = 1;
                    while (enumerator.MoveNext())
                    {
                        counter++;
                        if (counter * random.NextDouble() < 1.0)
                        {
                            selectedItem = enumerator.Current;
                        }
                    }

                    yield return selectedItem;
                    count--;
                }
            }
        }

        /// <summary>
        ///   Chooses <paramref name="count" /> elements from a sequence without repetition with equal chances for each element.
        ///   The items are returned in the same order as they appear in the sequence.
        /// </summary>
        /// <remarks>
        ///   Runtime complexity is O(N) for all sequences.
        ///   No exception is thrown if the sequence contains fewer items than there are to be selected.
        ///   The method is online.
        /// </remarks>
        /// <param name="random">The random number generator to use, its NextDouble() method must produce values in the range [0;1)</param>
        /// <param name="count">The number of items to be selected.</param>
        /// <param name="sourceCount">Optional parameter specifying the number of elements in the source enumerations</param>
        /// <returns>A sequence of elements that have been chosen randomly.</returns>
        public IEnumerable<T> SampleRandomWithoutRepetition(IRandomNumberGenerator random, int count, int sourceCount = -1)
        {
            if (sourceCount == -1)
            {
                var s = source.ToArray();
                sourceCount = s.Length;
                source = s;
            }

            var remaining = sourceCount;
            foreach (var item in source)
            {
                if (random.NextDouble() * remaining < count)
                {
                    count--;
                    yield return item;
                    if (count <= 0)
                    {
                        break;
                    }
                }

                remaining--;
            }
        }

        /// <summary>
        ///   Chooses one element of a sequence with a chance proportional or inverse-proportional to its weight.
        /// </summary>
        /// <remarks>Samples a single element as the overload with a count does.</remarks>
        /// <param name="random">The random number generator to use.</param>
        /// <param name="weights">The weight values for the items, one per item.</param>
        /// <param name="windowing">
        ///   Whether to subtract the smallest weight from every weight, or to subtract every weight from the largest when
        ///   choosing inverse-proportionally. The extreme item is then never chosen unless all weights are equal.
        /// </param>
        /// <param name="inverseProportional">Determines whether to choose proportionally (false) or inverse-proportionally (true).</param>
        /// <returns>The selected item.</returns>
        public T SampleProportional(IRandomNumberGenerator random, IEnumerable<double> weights, bool windowing = false, bool inverseProportional = false) =>
            CreateProportionalSampler(source, weights, windowing, inverseProportional).Sample(random);

        /// <summary>
        ///   Chooses elements out of a sequence with repetition. The chance that an item is selected is proportional or
        ///   inverse-proportional to the <paramref name="weights" />.
        /// </summary>
        /// <remarks>
        ///   Equal weights select uniformly. Without <paramref name="windowing" />, negative weights throw an
        ///   <see cref="InvalidOperationException" />, and choosing inverse-proportionally uses twice the largest weight
        ///   minus each weight. The prepared weights are sampled with a <see cref="WeightedItemSampler{T}" />, which takes
        ///   one draw per selected item and none when only one item can be chosen.
        /// </remarks>
        /// <param name="random">The random number generator to use.</param>
        /// <param name="count">The number of items to be selected.</param>
        /// <param name="weights">The weight values for the items, one per item.</param>
        /// <param name="windowing">
        ///   Whether to subtract the smallest weight from every weight, or to subtract every weight from the largest when
        ///   choosing inverse-proportionally. The extreme item is then never chosen unless all weights are equal.
        /// </param>
        /// <param name="inverseProportional">Determines whether to choose proportionally (false) or inverse-proportionally (true).</param>
        /// <returns>A sequence of selected items. The sequence might contain the same item more than once.</returns>
        public IEnumerable<T> SampleProportional(IRandomNumberGenerator random, int count, IEnumerable<double> weights, bool windowing = false, bool inverseProportional = false)
        {
            var sampler = CreateProportionalSampler(source, weights, windowing, inverseProportional);
            for (var i = 0; i < count; i++)
            {
                yield return sampler.Sample(random);
            }
        }

        /// <summary>
        ///   Same as <c>SampleProportional</c>, but chooses an item exactly once.
        /// </summary>
        /// <remarks>
        ///   In case both <paramref name="inverseProportional" /> and <paramref name="windowing" /> are false values must be &gt;
        ///   0,
        ///   otherwise an InvalidOperationException is thrown.
        ///   The method internally holds two arrays: One that is the sequence itself and another one for the values.
        ///   The method does not check if the number of elements in source and weights are the same.
        /// </remarks>
        /// <param name="random">The random number generator to use, its NextDouble() method must produce values in the range [0;1)</param>
        /// <param name="count">The number of items to be selected.</param>
        /// <param name="weights">The weight values for the items.</param>
        /// <param name="windowing">
        ///   Whether to subtract the smallest weight from every weight, or to subtract every weight from the largest when
        ///   choosing inverse-proportionally.
        /// </param>
        /// <param name="inverseProportional">Determines whether to choose proportionally (false) or inverse-proportionally (true).</param>
        /// <returns>
        ///   A sequence of selected items. Might actually be shorter than <paramref name="count" /> elements if source has
        ///   less than <paramref name="count" /> elements.
        /// </returns>
        public IEnumerable<T> SampleProportionalWithoutRepetition(IRandomNumberGenerator random, int count, IEnumerable<double> weights, bool windowing = false, bool inverseProportional = false) => source.SampleProportionalWithoutRepetition(random, weights, windowing, inverseProportional).Take(count);

        /// <summary>
        ///   Shuffles an enumerable and returns a new enumerable according to the Fisher-Yates shuffle.
        /// </summary>
        /// <remarks>
        ///   Note that the source enumerable is transformed into an array.
        ///   The implementation is described in
        ///   http://stackoverflow.com/questions/1287567/c-is-using-random-and-orderby-a-good-shuffle-algorithm.
        /// </remarks>
        /// <param name="random">
        ///   The random number generator, its Next(n) method must deliver uniformly distributed random numbers
        ///   in the range [0;n).
        /// </param>
        /// <returns>An enumerable with the elements shuffled.</returns>
        public IEnumerable<T> Shuffle(IRandomNumberGenerator random)
        {
            var elements = source.ToArray();
            for (var i = elements.Length - 1; i > 0; i--)
            {
                // Swap element "i" with a random earlier element (including itself)
                var swapIndex = random.NextInt(i + 1);
                yield return elements[swapIndex];
                elements[swapIndex] = elements[i];
                // we don't actually perform the swap, we can forget about the
                // swapped element because we already returned it.
            }

            if (elements.Length > 0)
            {
                yield return elements[0];
            }
        }
    }

    #region Proportional Helpers
    extension<T>(IEnumerable<T> source)
    {
        private IEnumerable<T> SampleProportionalWithoutRepetition(IRandomNumberGenerator random, IEnumerable<double> weights, bool windowing, bool inverseProportional)
        {
            var valueArray = PrepareProportional(weights, windowing, inverseProportional);
            var list = new LinkedList<Tuple<T, double>>(source.Zip(valueArray, Tuple.Create));
            var total = valueArray.Sum();

            while (list.Count > 0)
            {
                var cur = list.First;
                double ball = cur!.Value.Item2, sum = random.NextDouble() * total; // assert: sum < total. When there is only one item remaining: sum < ball
                while (ball < sum && cur.Next != null)
                {
                    cur = cur.Next;
                    ball += cur.Value.Item2;
                }

                yield return cur.Value.Item1;
                list.Remove(cur);
                total -= cur.Value.Item2;
            }
        }
    }

    private static WeightedItemSampler<T> CreateProportionalSampler<T>(IEnumerable<T> source, IEnumerable<double> weights, bool windowing, bool inverseProportional) =>
        new(source.ToArray(), PrepareProportional(weights, windowing, inverseProportional));

    private static double[] PrepareProportional(IEnumerable<double> weights, bool windowing, bool inverseProportional)
    {
        double maxValue = double.MinValue, minValue = double.MaxValue;
        var valueArray = weights.ToArray();

        foreach (var t in valueArray)
        {
            if (t > maxValue)
            {
                maxValue = t;
            }

            if (t < minValue)
            {
                minValue = t;
            }
        }

        if (minValue.IsAlmost(maxValue))
        {
            // all values are equal
            for (var i = 0; i < valueArray.Length; i++)
            {
                valueArray[i] = 1.0;
            }
        }
        else
        {
            if (windowing)
            {
                if (inverseProportional)
                {
                    InverseProportionalScale(valueArray, maxValue);
                }
                else
                {
                    ProportionalScale(valueArray, minValue);
                }
            }
            else
            {
                if (minValue < 0.0)
                {
                    throw new InvalidOperationException("Proportional selection without windowing does not work with values < 0.");
                }

                if (inverseProportional)
                {
                    InverseProportionalScale(valueArray, 2 * maxValue);
                }
            }
        }

        return valueArray;
    }

    private static void ProportionalScale(double[] values, double minValue)
    {
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = values[i] - minValue;
        }
    }

    private static void InverseProportionalScale(double[] values, double maxValue)
    {
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = maxValue - values[i];
        }
    }
    #endregion
}
