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
            var remaining = (long)end - start;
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
        public T SampleRandom(IRandomNumberGenerator random)
        {
            using var sample = source.SampleRandom(random, 1).GetEnumerator();
            return sample.MoveNext() ? sample.Current : throw new ArgumentException("Cannot sample an empty sequence.", nameof(source));
        }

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
                while (count > 0 && listSource.Count > 0)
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
                    if (!enumerator.MoveNext())
                        yield break;
                    var selectedItem = enumerator.Current;
                    var counter = 1L;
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
            if (count <= 0)
                yield break;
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

        /// <summary>Chooses one element of a sequence with a chance proportional to its weight.</summary>
        /// <remarks>Samples a single element as the overload with a count does.</remarks>
        /// <param name="random">The random number generator to use.</param>
        /// <param name="weights">The weight values for the items, one per item.</param>
        /// <returns>The selected item.</returns>
        /// <exception cref="ArgumentException">The sequence is empty, or the weights are neither empty nor one per item.</exception>
        public T SampleProportional(IRandomNumberGenerator random, IEnumerable<double> weights) =>
            new WeightedItemSampler<T>(source.ToValueArray(), weights.ToValueArray()).Sample(random);

        /// <summary>
        ///   Chooses elements out of a sequence with repetition. The chance that an item is selected is proportional to the
        ///   <paramref name="weights" />.
        /// </summary>
        /// <remarks>
        ///   The weights are sampled as given by a <see cref="WeightedItemSampler{T}" />: empty weights select uniformly,
        ///   positive finite weights participate proportionally, zero, negative and <see cref="double.NaN" /> weights are
        ///   never chosen, positive infinity overrides finite weights, and every item is chosen uniformly when none is
        ///   selectable. Each selected item takes at most one draw. A count of zero or less reads neither the sequence nor
        ///   the weights.
        /// </remarks>
        /// <param name="random">The random number generator to use.</param>
        /// <param name="count">The number of items to be selected.</param>
        /// <param name="weights">The weight values for the items, one per item.</param>
        /// <returns>A sequence of selected items. The sequence might contain the same item more than once.</returns>
        /// <exception cref="ArgumentException">The sequence is empty, or the weights are neither empty nor one per item.</exception>
        public IEnumerable<T> SampleProportional(IRandomNumberGenerator random, int count, IEnumerable<double> weights)
        {
            if (count <= 0)
            {
                yield break;
            }

            var sampler = new WeightedItemSampler<T>(source.ToValueArray(), weights.ToValueArray());
            for (var i = 0; i < count; i++)
            {
                yield return sampler.Sample(random);
            }
        }

        /// <summary>
        ///   Chooses up to <paramref name="count" /> items one after another, each position of the sequence at most once,
        ///   with a chance proportional to its weight among the positions not chosen yet.
        /// </summary>
        /// <remarks>
        ///   Each pick follows the weight rules of the <c>SampleProportional</c> overload with a count, applied to the
        ///   remaining items, so once only never-chosen weights remain, the rest are chosen uniformly. Equal items at
        ///   different positions can each be chosen. Each pick takes at most one draw.
        /// </remarks>
        /// <param name="random">The random number generator to use.</param>
        /// <param name="count">The number of items to be selected.</param>
        /// <param name="weights">The weight values for the items, one per item.</param>
        /// <returns>
        ///   A sequence of selected items, shorter than <paramref name="count" /> when the sequence has fewer items.
        /// </returns>
        /// <exception cref="ArgumentException">The weights are neither empty nor one per item.</exception>
        public IEnumerable<T> SampleProportionalWithoutRepetition(IRandomNumberGenerator random, int count, IEnumerable<double> weights) => source.SampleProportionalWithoutRepetition(random, weights).Take(count);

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
        private IEnumerable<T> SampleProportionalWithoutRepetition(IRandomNumberGenerator random, IEnumerable<double> weights)
        {
            var items = source.ToList();
            var remainingWeights = weights.ToList();
            if (remainingWeights.Count == 0)
            {
                // Empty weights select uniformly, as they do for the sampler.
                remainingWeights.AddRange(Enumerable.Repeat(1.0, items.Count));
            }

            EnsureOneWeightPerItem(items.Count, remainingWeights.Count, nameof(weights));

            var cumulativeWeights = new double[items.Count];
            while (items.Count > 0)
            {
                var index = SampleRemainingIndex(remainingWeights, cumulativeWeights, random);
                yield return items[index];
                items.RemoveAt(index);
                remainingWeights.RemoveAt(index);
            }
        }
    }

    private static void EnsureOneWeightPerItem(int itemCount, int weightCount, string parameterName)
    {
        if (weightCount != itemCount)
            throw new ArgumentException("Weights must have one entry for each item.", parameterName);
    }

    // Chooses an index as a WeightedIndexSampler over the weights would, with the same rules and draws, but reuses one
    // buffer for every pick instead of building a sampler, so sampling every item allocates linearly.
    private static int SampleRemainingIndex(List<double> weights, double[] cumulativeWeights, IRandomNumberGenerator random)
    {
        var count = weights.Count;
        if (count == 1)
            return 0;

        var positiveInfinityCount = 0;
        for (var i = 0; i < count; i++)
        {
            if (double.IsPositiveInfinity(weights[i]))
                positiveInfinityCount++;
        }

        if (positiveInfinityCount > 0)
            return NthIndex(weights, double.IsPositiveInfinity, positiveInfinityCount == 1 ? 0 : random.NextInt(positiveInfinityCount));

        var positiveWeightCount = 0;
        var maximumWeight = 0.0;
        var firstPositiveWeight = 0.0;
        var allPositiveWeightsEqual = true;
        var rawTotal = 0.0;
        foreach (var weight in weights)
        {
            if (double.IsNaN(weight) || weight <= 0)
                continue;

            if (positiveWeightCount == 0)
                firstPositiveWeight = weight;
            else if (!weight.Equals(firstPositiveWeight))
                allPositiveWeightsEqual = false;

            positiveWeightCount++;
            maximumWeight = Math.Max(maximumWeight, weight);
            rawTotal += weight;
        }

        if (positiveWeightCount == 0)
            return random.NextInt(count);

        if (allPositiveWeightsEqual)
            return NthIndex(weights, static weight => weight > 0, positiveWeightCount == 1 ? 0 : random.NextInt(positiveWeightCount));

        var scale = double.IsFinite(rawTotal) && rawTotal >= SmallestUnscaledTotal ? 1.0 : maximumWeight;
        var totalWeight = 0.0;
        for (var i = 0; i < count; i++)
        {
            if (weights[i] > 0)
                totalWeight += weights[i] / scale;

            cumulativeWeights[i] = totalWeight;
        }

        var scaledSample = random.NextDouble() * totalWeight;
        for (var i = 0; i < count; i++)
        {
            if (scaledSample < cumulativeWeights[i])
                return i;
        }

        for (var i = count - 1; i > 0; i--)
        {
            if (cumulativeWeights[i] > cumulativeWeights[i - 1])
                return i;
        }

        return 0;
    }

    private static int NthIndex(List<double> weights, Func<double, bool> isSelectable, int n)
    {
        for (var i = 0; i < weights.Count; i++)
        {
            if (isSelectable(weights[i]) && n-- == 0)
                return i;
        }

        throw new InvalidOperationException("Weighted sampling has no selectable entry.");
    }

    // The same threshold as WeightedIndexSampler: a smaller total is scaled so a draw times it stays normal.
    private static readonly double SmallestUnscaledTotal = Math.ScaleB(1.0, -969);
    #endregion
}
