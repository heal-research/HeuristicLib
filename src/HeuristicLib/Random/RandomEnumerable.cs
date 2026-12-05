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
        ///   Without <paramref name="windowing" /> or <paramref name="inverseProportional" />, the weights are sampled as
        ///   given by a <see cref="WeightedItemSampler{T}" />: empty weights select uniformly, positive finite weights
        ///   participate proportionally, zero, negative and <see cref="double.NaN" /> weights are never chosen, positive
        ///   infinity overrides finite weights, and every item is chosen uniformly when none is selectable. Choosing
        ///   inverse-proportionally without windowing uses twice the largest weight minus each weight and rejects negative
        ///   weights. Each selected item takes at most one draw. A count of zero or less reads neither the sequence nor the
        ///   weights.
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
        /// <exception cref="ArgumentException">The sequence is empty, or the weights are neither empty nor one per item.</exception>
        /// <exception cref="InvalidOperationException">A weight is negative when choosing inverse-proportionally without windowing.</exception>
        public IEnumerable<T> SampleProportional(IRandomNumberGenerator random, int count, IEnumerable<double> weights, bool windowing = false, bool inverseProportional = false)
        {
            if (count <= 0)
            {
                yield break;
            }

            var sampler = CreateProportionalSampler(source, weights, windowing, inverseProportional);
            for (var i = 0; i < count; i++)
            {
                yield return sampler.Sample(random);
            }
        }

        /// <summary>
        ///   Chooses up to <paramref name="count" /> distinct items one after another, each with a chance proportional or
        ///   inverse-proportional to its weight among the items not chosen yet.
        /// </summary>
        /// <remarks>
        ///   Each pick follows the weight rules of the <c>SampleProportional</c> overload with a count, applied to the
        ///   remaining items, so once only never-chosen weights remain, the rest are chosen uniformly. The weights are
        ///   prepared once, before the first pick.
        /// </remarks>
        /// <param name="random">The random number generator to use.</param>
        /// <param name="count">The number of items to be selected.</param>
        /// <param name="weights">The weight values for the items, one per item.</param>
        /// <param name="windowing">
        ///   Whether to subtract the smallest weight from every weight, or to subtract every weight from the largest when
        ///   choosing inverse-proportionally.
        /// </param>
        /// <param name="inverseProportional">Determines whether to choose proportionally (false) or inverse-proportionally (true).</param>
        /// <returns>
        ///   A sequence of distinct selected items, shorter than <paramref name="count" /> when the sequence has fewer items.
        /// </returns>
        /// <exception cref="ArgumentException">The weights are neither empty nor one per item.</exception>
        /// <exception cref="InvalidOperationException">A weight is negative when choosing inverse-proportionally without windowing.</exception>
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
            var items = source.ToList();
            var remainingWeights = PrepareProportional(weights, windowing, inverseProportional).ToList();
            if (remainingWeights.Count == 0)
            {
                // Empty weights select uniformly, as they do for the sampler.
                remainingWeights.AddRange(Enumerable.Repeat(1.0, items.Count));
            }

            while (items.Count > 0)
            {
                // The sampler rejects weights that do not match the remaining items one to one.
                var index = new WeightedIndexSampler(items.Count, remainingWeights).Sample(random);
                yield return items[index];
                items.RemoveAt(index);
                remainingWeights.RemoveAt(index);
            }
        }
    }

    private static WeightedItemSampler<T> CreateProportionalSampler<T>(IEnumerable<T> source, IEnumerable<double> weights, bool windowing, bool inverseProportional) =>
        new(source.ToArray(), PrepareProportional(weights, windowing, inverseProportional));

    // Without a transformation the weights reach the sampler unchanged and follow its weight semantics.
    private static double[] PrepareProportional(IEnumerable<double> weights, bool windowing, bool inverseProportional)
    {
        var values = weights.ToArray();
        if (!windowing && !inverseProportional)
        {
            return values;
        }

        double maxValue = double.MinValue, minValue = double.MaxValue;
        // Comparisons skip NaN weights, which stay NaN and are never chosen.
        foreach (var value in values)
        {
            if (value > maxValue)
            {
                maxValue = value;
            }

            if (value < minValue)
            {
                minValue = value;
            }
        }

        if (minValue.IsAlmost(maxValue))
        {
            Array.Fill(values, 1.0);
            return values;
        }

        if (windowing)
        {
            for (var i = 0; i < values.Length; i++)
            {
                values[i] = inverseProportional ? maxValue - values[i] : values[i] - minValue;
            }

            return values;
        }

        if (minValue < 0.0)
        {
            throw new InvalidOperationException("Inverse-proportional selection without windowing does not work with values < 0.");
        }

        // Twice the largest weight minus each weight, divided by the largest weight so that doubling cannot overflow.
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = 2.0 - (values[i] / maxValue);
        }

        return values;
    }
    #endregion
}
