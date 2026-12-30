using System.Buffers;
using System.Numerics;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// Fills the next population with the best candidates of the previous one and the offspring. If they are more than the
/// requested count, the best of them survive.
/// </summary>
/// <remarks>
/// Described as the elitist model by De Jong (1975), An Analysis of the Behavior of a Class of Genetic Adaptive
/// Systems, PhD thesis, University of Michigan.
/// </remarks>
[Configuration("ElitismReplacer")]
public sealed record ElitismReplacer<TCandidate>
    : StatelessReplacer<TCandidate>
{
    /// <summary>
    /// Gets the best candidates of the previous population that compete with the offspring. An integer is an exact count, which
    /// is expected to be nonnegative. A fraction is a share of the requested count, rounded up and expected in
    /// <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>
    /// The requested count is the size of the next population, so the share depends on the size of neither the previous
    /// population nor the offspring. <see cref="CountOrFraction.ToCount"/> describes the rounding, by which a positive share
    /// retains at least one candidate. A value at most zero and <c>NaN</c> retain no previous candidates. A value above the
    /// requested count is capped at it.
    /// <para>
    /// An elite loses its place only to better offspring, and only when there are more offspring than the elites leave
    /// places for. Without elites, an objective without a total order serves too. Its surplus offspring cannot be ranked, so
    /// the first ones survive.
    /// </para>
    /// </remarks>
    public CountOrFraction Elites { get; init; }

    public static Parameter<ElitismReplacer<TCandidate>, CountOrFraction> ElitesParameter { get; } =
        new(nameof(Elites), static replacer => replacer.Elites, static (replacer, value) => replacer with { Elites = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ElitesParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        if (Elites.ToCount(referenceCount: 1) > 0)
            context.RequireTotalOrder(ElitesParameter);
    }

    public ElitismReplacer(CountOrFraction elites)
    {
        Elites = elites;
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace(IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation, IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        ElitismReplacer.Replace(previousPopulation, offspringPopulation, objective, count, Elites);
}

public static class ElitismReplacer
{
    public static ElitismReplacer<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, CountOrFraction elites) => new(elites);

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace<TCandidate>(
        IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation,
        IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation,
        ObjectiveDirections objective,
        int count,
        CountOrFraction elites)
    {
        var eliteCount = Math.Clamp(elites.ToCount(count), 0, count);
        if (count == 0)
            return [];

        var offspringCount = offspringPopulation.Count;
        if (eliteCount == 0 && (offspringCount <= count || !objective.HasTotalOrder))
        {
            var take = Math.Min(offspringCount, count);
            if (take == 0)
                return [];

            var result = new EvaluatedCandidate<TCandidate>[take];
            CopyRange(offspringPopulation, result, 0, take);
            return result;
        }

        var order = objective.GetRequiredTotalOrder();
        var prevCount = previousPopulation.Count;
        var actualElites = Math.Min(eliteCount, prevCount);
        var totalCompetitors = actualElites + offspringCount;
        if (totalCompetitors == 0)
            return [];

        if (totalCompetitors <= count)
        {
            var result = new EvaluatedCandidate<TCandidate>[totalCompetitors];
            if (actualElites == 1)
                result[0] = FindBest(previousPopulation, order);
            else if (actualElites > 1)
                SelectBestInto(previousPopulation, order, actualElites, result);
            CopyRange(offspringPopulation, result, actualElites, offspringCount);
            return result;
        }

        var rentedCompetitors = ArrayPool<EvaluatedCandidate<TCandidate>>.Shared.Rent(totalCompetitors);
        try
        {
            if (actualElites == 1)
                rentedCompetitors[0] = FindBest(previousPopulation, order);
            else if (actualElites > 1)
                SelectBestInto(previousPopulation, order, actualElites, rentedCompetitors.AsSpan(0, actualElites));

            CopyRange(offspringPopulation, rentedCompetitors, actualElites, offspringCount);
            var selected = new EvaluatedCandidate<TCandidate>[count];
            SelectBestFromArrayInto(rentedCompetitors, totalCompetitors, order, count, selected);
            return selected;
        }
        finally
        {
            ArrayPool<EvaluatedCandidate<TCandidate>>.Shared.Return(rentedCompetitors, clearArray: true);
        }
    }

    private static void CopyRange<TCandidate>(
        IReadOnlyList<EvaluatedCandidate<TCandidate>> source,
        EvaluatedCandidate<TCandidate>[] destination,
        int destinationIndex,
        int count)
    {
        if (count == 0)
            return;

        if (source is EvaluatedCandidate<TCandidate>[] array)
        {
            Array.Copy(array, 0, destination, destinationIndex, count);
            return;
        }

        if (source is ValueArray<EvaluatedCandidate<TCandidate>> valueArray)
        {
            valueArray.AsSpan().Slice(0, count).CopyTo(destination.AsSpan(destinationIndex, count));
            return;
        }

        for (var i = 0; i < count; i++)
            destination[destinationIndex + i] = source[i];
    }

    private static EvaluatedCandidate<TCandidate> FindBest<TCandidate>(
        IReadOnlyList<EvaluatedCandidate<TCandidate>> candidates,
        IComparer<ObjectiveVector> order)
    {
        return FindBest(candidates, candidates.Count, order);
    }

    private static EvaluatedCandidate<TCandidate> FindBest<TCandidate>(
        IReadOnlyList<EvaluatedCandidate<TCandidate>> candidates,
        int count,
        IComparer<ObjectiveVector> order)
    {
        var best = candidates[0];
        for (var i = 1; i < count; i++)
        {
            var current = candidates[i];
            if (order.Compare(current.ObjectiveVector, best.ObjectiveVector) < 0)
                best = current;
        }

        return best;
    }

    private static void SelectBestInto<TCandidate>(
        IReadOnlyList<EvaluatedCandidate<TCandidate>> candidates,
        IComparer<ObjectiveVector> order,
        int k,
        Span<EvaluatedCandidate<TCandidate>> destination)
    {
        var n = candidates.Count;
        if (k <= 8)
        {
            // Maintain the best k indices sorted in ascending order; strict < keeps earlier indices on ties.
            Span<int> top = stackalloc int[k];
            var filled = 0;
            for (var i = 0; i < n; i++)
            {
                var current = candidates[i].ObjectiveVector;
                if (filled < k)
                {
                    var pos = filled++;
                    while (pos > 0 && order.Compare(current, candidates[top[pos - 1]].ObjectiveVector) < 0)
                    {
                        top[pos] = top[pos - 1];
                        pos--;
                    }

                    top[pos] = i;
                }
                else if (order.Compare(current, candidates[top[k - 1]].ObjectiveVector) < 0)
                {
                    var pos = k - 1;
                    while (pos > 0 && order.Compare(current, candidates[top[pos - 1]].ObjectiveVector) < 0)
                    {
                        top[pos] = top[pos - 1];
                        pos--;
                    }

                    top[pos] = i;
                }
            }

            for (var i = 0; i < k; i++)
                destination[i] = candidates[top[i]];
            return;
        }

        var rented = ArrayPool<EvaluatedCandidate<TCandidate>>.Shared.Rent(n);
        try
        {
            CopyRange(candidates, rented, 0, n);
            SelectBestFromArrayInto(rented, n, order, k, destination);
        }
        finally
        {
            ArrayPool<EvaluatedCandidate<TCandidate>>.Shared.Return(rented, clearArray: true);
        }
    }

    private static void SelectBestFromArrayInto<TCandidate>(
        EvaluatedCandidate<TCandidate>[] items,
        int n,
        IComparer<ObjectiveVector> order,
        int k,
        Span<EvaluatedCandidate<TCandidate>> destination)
    {
        if (k == 1)
        {
            destination[0] = FindBest(items, n, order);
            return;
        }

        var rentedIndices = StackAllocation.Fits<int>(n) ? null : ArrayPool<int>.Shared.Rent(n);
        try
        {
            Span<int> indices = rentedIndices is not null ? rentedIndices.AsSpan(0, n) : stackalloc int[n];
            for (var i = 0; i < n; i++)
                indices[i] = i;

            var comparer = new StableIndexComparer<TCandidate>(items, order);
            if (k < n)
            {
                var maxDepth = 2 * (BitOperations.Log2((uint)n) + 1);
                PartialSelect(indices, k, comparer, maxDepth);
            }

            indices.Slice(0, k).Sort(comparer);
            for (var i = 0; i < k; i++)
                destination[i] = items[indices[i]];
        }
        finally
        {
            if (rentedIndices is not null)
                ArrayPool<int>.Shared.Return(rentedIndices);
        }
    }

    private static void PartialSelect<TCandidate>(
        Span<int> indices,
        int k,
        StableIndexComparer<TCandidate> comparer,
        int depthLimit)
    {
        var left = 0;
        var right = indices.Length - 1;
        while (left < right && left < k)
        {
            if (right - left <= 16 || depthLimit == 0)
            {
                indices.Slice(left, right - left + 1).Sort(comparer);
                return;
            }

            depthLimit--;
            var mid = left + ((right - left) >> 1);
            if (comparer.Compare(indices[mid], indices[left]) < 0)
                (indices[left], indices[mid]) = (indices[mid], indices[left]);
            if (comparer.Compare(indices[right], indices[left]) < 0)
                (indices[left], indices[right]) = (indices[right], indices[left]);
            if (comparer.Compare(indices[right], indices[mid]) < 0)
                (indices[mid], indices[right]) = (indices[right], indices[mid]);

            var pivot = indices[mid];
            (indices[mid], indices[right - 1]) = (indices[right - 1], indices[mid]);

            var i = left;
            var j = right - 1;
            while (true)
            {
                do
                    i++;
                while (i < right && comparer.Compare(indices[i], pivot) < 0);

                do
                    j--;
                while (j > left && comparer.Compare(pivot, indices[j]) < 0);

                if (i >= j)
                    break;
                (indices[i], indices[j]) = (indices[j], indices[i]);
            }

            (indices[i], indices[right - 1]) = (indices[right - 1], indices[i]);
            if (k == i)
                return;
            if (k < i)
                right = i - 1;
            else
                left = i + 1;
        }
    }

    private readonly struct StableIndexComparer<TCandidate>(
        EvaluatedCandidate<TCandidate>[] items,
        IComparer<ObjectiveVector> order) : IComparer<int>
    {
        public int Compare(int x, int y)
        {
            var cmp = order.Compare(items[x].ObjectiveVector, items[y].ObjectiveVector);
            return cmp != 0 ? cmp : x.CompareTo(y);
        }
    }
}
