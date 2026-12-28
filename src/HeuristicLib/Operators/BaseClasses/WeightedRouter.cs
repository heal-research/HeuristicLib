using System.Buffers;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Operators;

/// <summary>
/// Routes each item of a call to a weighted choice, hands every choice its items as one batch and returns the results in
/// item order.
/// </summary>
/// <remarks>
/// Weights use <see cref="WeightedIndexSampler"/> semantics and are compiled once. Routing assigns every item before
/// handling any batch, then handles the batches in choice order and skips choices that received no items. When every
/// item goes to the same choice, that choice receives all items, as the original inputs where there are any. Each batch
/// must produce exactly one result per item, in batch order; a mismatch throws <see cref="InvalidOperationException"/>.
/// The supplied random source draws the assignments. When the items go to several choices, each batch is handled with its
/// own fork of that source, keyed by the index of its choice, so the choices do not repeat each other's draws. A choice
/// that receives all items is the only call and receives the supplied source itself. An item operation's routed executor,
/// a <see cref="RoutingExecutor{TExecutor}"/>, routes the items of each call through it.
/// </remarks>
public sealed class WeightedRouter<TChoice>
{
    private readonly ImmutableArray<TChoice> choices;
    private readonly WeightedIndexSampler sampler;

    public WeightedRouter(IReadOnlyList<TChoice> choices, IReadOnlyList<double>? weights = null)
        : this(choices, new WeightedIndexSampler(choices.Count, weights))
    {
    }

    internal WeightedRouter(IReadOnlyList<TChoice> choices, WeightedIndexSampler sampler)
    {
        this.choices = [.. choices];
        this.sampler = sampler;
    }

    /// <summary>Routes each input to a choice and returns the results in input order.</summary>
    /// <remarks>The handler receives a choice, the inputs of its batch and the random source of that batch.</remarks>
    public IReadOnlyList<TOutput> Route<TInput, TOutput>(IReadOnlyList<TInput> inputs, IRandomNumberGenerator random, Func<TChoice, IReadOnlyList<TInput>, IRandomNumberGenerator, IReadOnlyList<TOutput>> handle)
    {
        var count = inputs.Count;
        if (count == 0)
            return [];

        if (sampler.TryGetConstantIndex(out var constantChoice))
            return CheckCount(handle(choices[constantChoice], inputs, random), count);

        var choiceCount = choices.Length;
        var rentedAssignments = StackAllocation.Fits<int>(count) ? null : ArrayPool<int>.Shared.Rent(count);
        var rentedCounts = StackAllocation.Fits<int>(choiceCount) ? null : ArrayPool<int>.Shared.Rent(choiceCount);
        try
        {
            Span<int> assignments = rentedAssignments is not null ? rentedAssignments.AsSpan(0, count) : stackalloc int[count];
            Span<int> counts = rentedCounts is not null ? rentedCounts.AsSpan(0, choiceCount) : stackalloc int[choiceCount];
            sampler.SampleBatch(random, assignments, counts, out var allSame, out var firstChoice);

            if (allSame)
                return CheckCount(handle(choices[firstChoice], inputs, random), count);

            if (choiceCount == 2)
                return RouteBinary(inputs, assignments, counts[0], counts[1], random, handle);

            var batches = new TInput[choiceCount][];
            var batchPositions = new int[choiceCount][];
            var rentedNext = StackAllocation.Fits<int>(choiceCount) ? null : ArrayPool<int>.Shared.Rent(choiceCount);
            try
            {
                Span<int> next = rentedNext is not null ? rentedNext.AsSpan(0, choiceCount) : stackalloc int[choiceCount];
                next.Clear();
                for (var c = 0; c < choiceCount; c++)
                {
                    if (counts[c] > 0)
                    {
                        batches[c] = new TInput[counts[c]];
                        batchPositions[c] = new int[counts[c]];
                    }
                }

                for (var i = 0; i < count; i++)
                {
                    var c = assignments[i];
                    var slot = next[c]++;
                    batches[c][slot] = inputs[i];
                    batchPositions[c][slot] = i;
                }
            }
            finally
            {
                if (rentedNext is not null)
                    ArrayPool<int>.Shared.Return(rentedNext);
            }

            var results = new TOutput[count];
            for (var choice = 0; choice < choiceCount; choice++)
            {
                var length = counts[choice];
                if (length == 0)
                    continue;

                var batchResults = handle(choices[choice], batches[choice], random.Fork(choice));
                CheckCount(batchResults, length);
                var pos = batchPositions[choice];
                for (var i = 0; i < length; i++)
                    results[pos[i]] = batchResults[i];
            }

            return results;
        }
        finally
        {
            if (rentedAssignments is not null)
                ArrayPool<int>.Shared.Return(rentedAssignments);
            if (rentedCounts is not null)
                ArrayPool<int>.Shared.Return(rentedCounts);
        }
    }

    /// <summary>Routes each of <paramref name="count"/> items to a choice and returns the results in item order.</summary>
    /// <remarks>The handler receives a choice, the positions of its items in ascending order and the random source of that batch.</remarks>
    public IReadOnlyList<TOutput> Route<TOutput>(int count, IRandomNumberGenerator random, Func<TChoice, IReadOnlyList<int>, IRandomNumberGenerator, IReadOnlyList<TOutput>> handle)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count == 0)
            return [];

        if (sampler.TryGetConstantIndex(out var constantChoice))
        {
            var allPositions = new int[count];
            for (var i = 0; i < count; i++)
                allPositions[i] = i;
            return CheckCount(handle(choices[constantChoice], allPositions, random), count);
        }

        var choiceCount = choices.Length;
        var rentedAssignments = StackAllocation.Fits<int>(count) ? null : ArrayPool<int>.Shared.Rent(count);
        var rentedCounts = StackAllocation.Fits<int>(choiceCount) ? null : ArrayPool<int>.Shared.Rent(choiceCount);
        try
        {
            Span<int> assignments = rentedAssignments is not null ? rentedAssignments.AsSpan(0, count) : stackalloc int[count];
            Span<int> counts = rentedCounts is not null ? rentedCounts.AsSpan(0, choiceCount) : stackalloc int[choiceCount];
            sampler.SampleBatch(random, assignments, counts, out var allSame, out var firstChoice);

            if (allSame)
            {
                var allPositions = new int[count];
                for (var i = 0; i < count; i++)
                    allPositions[i] = i;
                return CheckCount(handle(choices[firstChoice], allPositions, random), count);
            }

            var batchPositions = new int[choiceCount][];
            var rentedNext = StackAllocation.Fits<int>(choiceCount) ? null : ArrayPool<int>.Shared.Rent(choiceCount);
            try
            {
                Span<int> next = rentedNext is not null ? rentedNext.AsSpan(0, choiceCount) : stackalloc int[choiceCount];
                next.Clear();
                for (var c = 0; c < choiceCount; c++)
                {
                    if (counts[c] > 0)
                        batchPositions[c] = new int[counts[c]];
                }

                for (var i = 0; i < count; i++)
                {
                    var c = assignments[i];
                    batchPositions[c][next[c]++] = i;
                }
            }
            finally
            {
                if (rentedNext is not null)
                    ArrayPool<int>.Shared.Return(rentedNext);
            }

            var results = new TOutput[count];
            for (var choice = 0; choice < choiceCount; choice++)
            {
                var length = counts[choice];
                if (length == 0)
                    continue;

                var pos = batchPositions[choice];
                var batchResults = handle(choices[choice], pos, random.Fork(choice));
                CheckCount(batchResults, length);
                for (var i = 0; i < length; i++)
                    results[pos[i]] = batchResults[i];
            }

            return results;
        }
        finally
        {
            if (rentedAssignments is not null)
                ArrayPool<int>.Shared.Return(rentedAssignments);
            if (rentedCounts is not null)
                ArrayPool<int>.Shared.Return(rentedCounts);
        }
    }

    // The same choices and weights with the choices typed as TOther, such as children resolved as executors.
    internal WeightedRouter<TOther> Cast<TOther>()
        where TOther : class
    {
        return new(choices.Select(choice => (TOther)(object)choice!).ToArray(), sampler);
    }

    private TOutput[] RouteBinary<TInput, TOutput>(
        IReadOnlyList<TInput> inputs,
        ReadOnlySpan<int> assignments,
        int count0,
        int count1,
        IRandomNumberGenerator random,
        Func<TChoice, IReadOnlyList<TInput>, IRandomNumberGenerator, IReadOnlyList<TOutput>> handle)
    {
        var batch0 = new TInput[count0];
        var batch1 = new TInput[count1];
        var i0 = 0;
        var i1 = 0;
        for (var i = 0; i < assignments.Length; i++)
        {
            if (assignments[i] == 0)
                batch0[i0++] = inputs[i];
            else
                batch1[i1++] = inputs[i];
        }

        var res0 = CheckCount(handle(choices[0], batch0, random.Fork(0)), count0);
        var res1 = CheckCount(handle(choices[1], batch1, random.Fork(1)), count1);

        var results = new TOutput[assignments.Length];
        i0 = 0;
        i1 = 0;
        for (var i = 0; i < assignments.Length; i++)
            results[i] = assignments[i] == 0 ? res0[i0++] : res1[i1++];

        return results;
    }

    private static IReadOnlyList<TOutput> CheckCount<TOutput>(IReadOnlyList<TOutput> batchResults, int batchSize) =>
        batchResults.Count == batchSize
            ? batchResults
            : throw new InvalidOperationException("A routed choice returned a result count that does not match its batch size.");
}

public static class WeightedRouter
{
    /// <summary>Creates a router that sends each input to one of <paramref name="choices"/> uniformly.</summary>
    public static WeightedRouter<TChoice> Create<TChoice>(params IReadOnlyList<TChoice> choices) =>
        new(choices);

    /// <summary>Creates a router that sends each input to one of <paramref name="choices"/> by its weight.</summary>
    public static WeightedRouter<TChoice> Create<TChoice>(IReadOnlyList<TChoice> choices, IReadOnlyList<double> weights) =>
        new(choices, weights);

    /// <summary>
    /// Creates a router that sends each input to <see langword="true"/> with probability <paramref name="rate"/> and to
    /// <see langword="false"/> otherwise.
    /// </summary>
    /// <remarks>
    /// The rate is applied as a threshold against a random value in <c>[0, 1)</c>. A rate at most zero, negative infinity
    /// and <c>NaN</c> route every input to <see langword="false"/>; a rate at least one and positive infinity route every
    /// input to <see langword="true"/>. Neither extreme draws from the random source.
    /// </remarks>
    public static WeightedRouter<bool> AtRate(double rate) => new([true, false], RateWeights(rate));

    /// <summary>
    /// Creates a router that sends each input to <paramref name="choice"/> with probability <paramref name="rate"/>
    /// and to <see langword="null"/> otherwise.
    /// </summary>
    /// <remarks>
    /// A rate at most zero, negative infinity and <c>NaN</c> route every input to <see langword="null"/>; a rate at
    /// least one and positive infinity route every input to <paramref name="choice"/>. Neither extreme draws from the
    /// random source. The handler defines the behavior of the null choice, such as passing a batch through unchanged.
    /// </remarks>
    public static WeightedRouter<TChoice?> AtRate<TChoice>(TChoice choice, double rate)
        where TChoice : class =>
        new([choice, null], RateWeights(rate));

    /// <summary>Weights that select the first of two entries with probability <paramref name="rate"/>.</summary>
    /// <remarks>
    /// <c>1 - NaN</c> is <c>NaN</c>, and two unselectable weights fall back to uniform sampling, so a <c>NaN</c> rate
    /// makes the second entry certain instead.
    /// </remarks>
    internal static double[] RateWeights(double rate) =>
        [rate, double.IsNaN(rate) ? double.PositiveInfinity : 1 - rate];
}
