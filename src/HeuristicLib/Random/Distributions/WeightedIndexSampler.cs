namespace HEAL.HeuristicLib;

/// <summary>
/// Repeatedly samples an index from a weighted set of entries.
/// </summary>
/// <remarks>
/// <para>
/// The sampled entry count is fixed at construction. Null or empty weights select uniformly, while nonempty weights
/// must contain one value per entry. Configured weights are retained exactly as supplied and compiled once into an
/// internal sampling representation. Weight values are never rejected or normalized away, so a uniform sampler,
/// <c>[1, 1]</c> and <c>[∞, ∞]</c> all sample uniformly but remain distinguishable configurations.
/// </para>
/// <para>
/// Positive finite weights participate proportionally. Zero, negative finite weights, negative infinity and
/// <see cref="double.NaN"/> mean never. Positive infinity overrides all finite weights, and several infinite entries
/// share the sampling uniformly. When no entry is selectable, sampling falls back to uniform across all entries.
/// </para>
/// <para>
/// <see cref="Weights"/> is the only member a <c>with</c> expression may set, so <c>sampler with { Weights = … }</c>
/// reweights the unchanged entry count.
/// </para>
/// </remarks>
public sealed record WeightedIndexSampler : IDistribution<int>
{
    /// <summary>Gets the fixed number of sampled entries.</summary>
    public int Count { get; }

    /// <summary>
    /// Gets the configured weights, exactly as supplied, or an empty collection for uniform sampling. Setting them
    /// compiles the sampling representation once.
    /// </summary>
    public ValueArray<double> Weights
    {
        get;
        init
        {
            if (!value.IsEmpty && value.Count != Count)
                throw new ArgumentException("Weights must have one entry for each sampled entry.", nameof(value));

            field = value;
            CompileWeights(value, out totalWeight, out cumulativeWeights, out firstEntryShortcut, out selectableIndices);
        }
    }

    // The library engines draw multiples of 2^-53, so a total from 2^-969 keeps every nonzero scaled draw normal.
    private static readonly double SmallestUnscaledTotal = Math.ScaleB(1.0, -969);

    private readonly double totalWeight;
    private readonly double[] cumulativeWeights = [];

    // A draw below this total selects the first entry without a search. It is the first running total when that entry
    // holds at least three quarters of the weight, and zero otherwise, because a branch taken about half of the time
    // is mispredicted so often that it costs more than the search it skips.
    private readonly double firstEntryShortcut;
    private readonly int[] selectableIndices = [];

    /// <summary>
    /// Constructs a sampler over <paramref name="count"/> entries, using uniform selection when
    /// <paramref name="weights"/> is null or empty.
    /// </summary>
    public WeightedIndexSampler(int count, IReadOnlyList<double>? weights = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        // Count must be assigned first, because the Weights accessor validates against it.
        Count = count;
        Weights = weights is null ? ValueArray<double>.Empty : weights.ToValueArray();
    }

    /// <summary>Constructs a sampler whose entry count and relative probabilities come from <paramref name="weights"/>.</summary>
    public WeightedIndexSampler(IReadOnlyList<double> weights)
        : this(GetWeightCount(weights), weights)
    {
    }

    private static void CompileWeights(ValueArray<double> weights, out double totalWeight, out double[] cumulativeWeights, out double firstEntryShortcut, out int[] selectableIndices)
    {
        totalWeight = 0;
        cumulativeWeights = [];
        firstEntryShortcut = 0;
        selectableIndices = [];

        var positiveInfinityCount = 0;
        var positiveWeightCount = 0;
        var minimumWeight = double.PositiveInfinity;
        var maximumWeight = 0.0;
        var rawTotal = 0.0;
        var weightSpan = weights.AsSpan();
        foreach (var weight in weightSpan)
        {
            if (double.IsPositiveInfinity(weight))
                positiveInfinityCount++;
            else if (weight > 0)
            {
                positiveWeightCount++;
                minimumWeight = Math.Min(minimumWeight, weight);
                maximumWeight = Math.Max(maximumWeight, weight);
                rawTotal += weight;
            }
        }

        if (positiveInfinityCount > 0)
        {
            if (positiveInfinityCount < weightSpan.Length)
                selectableIndices = GetPositiveInfinityIndices(weightSpan, positiveInfinityCount);
            return;
        }

        if (positiveWeightCount == 0)
            return;

        if (minimumWeight.CompareTo(maximumWeight) == 0)
        {
            if (positiveWeightCount < weightSpan.Length)
                selectableIndices = GetPositiveIndices(weightSpan, positiveWeightCount);
            return;
        }

        // Dividing by the largest weight only guards a sum that overflows, or one so small that a draw times it would
        // lose precision as a subnormal. Otherwise the weights are summed as given, so [rate, 1 - rate] totals exactly
        // one and the first entry is chosen exactly when the draw is below rate.
        var unscaled = double.IsFinite(rawTotal) && rawTotal >= SmallestUnscaledTotal;
        cumulativeWeights = new double[weightSpan.Length];
        if (unscaled)
        {
            for (var i = 0; i < weightSpan.Length; i++)
            {
                var weight = weightSpan[i];
                if (weight > 0)
                    totalWeight += weight;

                cumulativeWeights[i] = totalWeight;
            }
        }
        else
        {
            for (var i = 0; i < weightSpan.Length; i++)
            {
                var weight = weightSpan[i];
                if (weight > 0)
                    totalWeight += weight / maximumWeight;

                cumulativeWeights[i] = totalWeight;
            }
        }

        if (cumulativeWeights[0] >= 0.75 * totalWeight)
            firstEntryShortcut = cumulativeWeights[0];
    }

    private static int GetWeightCount(IReadOnlyList<double> weights)
    {
        if (weights.Count == 0)
            throw new ArgumentException("Weights must not be empty. Use the count constructor for uniform sampling.", nameof(weights));

        return weights.Count;
    }

    internal bool TryGetConstantIndex(out int constantIndex)
    {
        if (Count == 1)
        {
            constantIndex = 0;
            return true;
        }

        if (cumulativeWeights.Length == 0 && selectableIndices.Length == 1)
        {
            constantIndex = selectableIndices[0];
            return true;
        }

        constantIndex = 0;
        return false;
    }

    internal void SampleBatch(IRandomNumberGenerator random, Span<int> assignments, Span<int> counts, out bool allSame, out int firstChoice)
    {
        var n = assignments.Length;
        if (cumulativeWeights.Length == 2 && cumulativeWeights[0] < totalWeight)
        {
            var threshold = cumulativeWeights[0];
            var total = totalWeight;
            var count0 = 0;
            for (var i = 0; i < n; i++)
            {
                var choice = (random.NextDouble() * total) < threshold ? 0 : 1;
                assignments[i] = choice;
                count0 += 1 - choice;
            }

            counts[0] = count0;
            counts[1] = n - count0;
            firstChoice = assignments[0];
            allSame = count0 == 0 || count0 == n;
            return;
        }

        counts.Clear();
        firstChoice = Sample(random);
        assignments[0] = firstChoice;
        counts[firstChoice] = 1;
        allSame = true;
        for (var i = 1; i < n; i++)
        {
            var choice = Sample(random);
            assignments[i] = choice;
            counts[choice]++;
            if (choice != firstChoice)
                allSame = false;
        }
    }

    /// <summary>Samples an entry index in <c>[0, Count)</c>.</summary>
    public int Sample(IRandomNumberGenerator random)
    {
        if (Count == 1)
            return 0;

        if (cumulativeWeights.Length > 0)
            return SampleWeightedIndex(random.NextDouble());

        if (selectableIndices.Length == 1)
            return selectableIndices[0];

        if (selectableIndices.Length > 1)
            return selectableIndices[random.NextInt(selectableIndices.Length)];

        return random.NextInt(Count);
    }

    private int SampleWeightedIndex(double sample)
    {
        var scaledSample = sample * totalWeight;

        // Like the search, the shortcut moves past a running total equal to the draw. A NaN draw never takes it.
        if (scaledSample < firstEntryShortcut)
            return 0;

        // The last running total is the total itself. A draw at or above it, or an invalid NaN draw, selects the last
        // entry with a positive weight.
        if (!(scaledSample < totalWeight))
            return GetLastPositiveWeightIndex();

        // Find the first running total above the draw. A zero weight repeats the previous total, so the search moves
        // past totals equal to the draw. Each step halves the range and adds the comparison instead of branching on it.
        var index = 0;
        var length = cumulativeWeights.Length;

        // Restrict the search when the first eight entries hold most of the weight. The 64-entry cutoff is a
        // heuristic to avoid the extra comparison on small tables.
        if (length > 64 && scaledSample < cumulativeWeights[7])
            length = 8;

        for (; length > 1; length -= length / 2)
        {
            var half = length / 2;
            index += (cumulativeWeights[index + half] <= scaledSample ? 1 : 0) * half;
        }

        return index + (cumulativeWeights[index] <= scaledSample ? 1 : 0);
    }

    private int GetLastPositiveWeightIndex()
    {
        for (var i = cumulativeWeights.Length - 1; i > 0; i--)
        {
            if (cumulativeWeights[i] > cumulativeWeights[i - 1])
                return i;
        }

        return 0;
    }

    private static int[] GetPositiveInfinityIndices(ReadOnlySpan<double> weights, int count)
    {
        var indices = new int[count];
        var resultIndex = 0;
        for (var i = 0; i < weights.Length; i++)
        {
            if (double.IsPositiveInfinity(weights[i]))
                indices[resultIndex++] = i;
        }

        return indices;
    }

    private static int[] GetPositiveIndices(ReadOnlySpan<double> weights, int count)
    {
        var indices = new int[count];
        var resultIndex = 0;
        for (var i = 0; i < weights.Length; i++)
        {
            if (weights[i] > 0)
                indices[resultIndex++] = i;
        }

        return indices;
    }

    /// <summary>
    /// Compares the fixed entry count and configured weights. The compiled sampling representation is derived from
    /// them and never participates, so a type holding a <see cref="WeightedIndexSampler"/> compares by configuration.
    /// </summary>
    public bool Equals(WeightedIndexSampler? other) =>
        other is not null && Count == other.Count && Weights.Equals(other.Weights);

    public override int GetHashCode() => HashCode.Combine(Count, Weights);

    public override string ToString() => Weights.IsEmpty ? $"uniform over {Count}" : Weights.ToString();
}
