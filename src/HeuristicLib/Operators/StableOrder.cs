namespace HEAL.HeuristicLib.Operators;

/// <summary>
/// Takes the leading items of a stable sort for operators that rank a population on every call. The result equals
/// <c>OrderBy(key, comparer).Take(count)</c>, or <c>OrderByDescending</c> when descending: items with equal keys keep
/// their original order.
/// </summary>
/// <remarks>
/// A single item is found by a linear scan. Longer results sort an index array, which costs one array and one comparer
/// instead of the buffers LINQ keeps for elements, keys and its own index map.
/// </remarks>
internal static class StableOrder
{
    public static TItem[] Take<TItem, TKey>(IReadOnlyList<TItem> items, Func<TItem, TKey> key, IComparer<TKey> comparer, int count, bool descending = false)
    {
        var taken = new TItem[Math.Clamp(count, 0, items.Count)];
        CopyFirst(items, key, comparer, descending, taken);

        return taken;
    }

    public static int[] TakeIndices<TItem, TKey>(IReadOnlyList<TItem> items, Func<TItem, TKey> key, IComparer<TKey> comparer, int count, bool descending = false)
    {
        var length = Math.Clamp(count, 0, items.Count);
        switch (length)
        {
            case 0:
                return [];
            case 1:
                return [IndexOfFirst(items, key, comparer, descending)];
        }

        var order = Sort(items, key, comparer, descending);

        return length == order.Length ? order : order[..length];
    }

    /// <summary>
    /// Fills <paramref name="destination"/> with the first items of the stable order. Its length must not exceed the
    /// number of items.
    /// </summary>
    public static void CopyFirst<TItem, TKey>(IReadOnlyList<TItem> items, Func<TItem, TKey> key, IComparer<TKey> comparer, bool descending, Span<TItem> destination)
    {
        switch (destination.Length)
        {
            case 0:
                return;
            case 1:
                destination[0] = items[IndexOfFirst(items, key, comparer, descending)];
                return;
        }

        var order = Sort(items, key, comparer, descending);
        for (var i = 0; i < destination.Length; i++)
        {
            destination[i] = items[order[i]];
        }
    }

    private static int IndexOfFirst<TItem, TKey>(IReadOnlyList<TItem> items, Func<TItem, TKey> key, IComparer<TKey> comparer, bool descending)
    {
        var first = 0;
        var firstKey = key(items[0]);
        for (var i = 1; i < items.Count; i++)
        {
            // Only a strictly preceding key replaces the current first item, so the earliest of equal keys wins.
            var itemKey = key(items[i]);
            var comparison = comparer.Compare(itemKey, firstKey);
            if (descending ? comparison > 0 : comparison < 0)
            {
                first = i;
                firstKey = itemKey;
            }
        }

        return first;
    }

    private static int[] Sort<TItem, TKey>(IReadOnlyList<TItem> items, Func<TItem, TKey> key, IComparer<TKey> comparer, bool descending)
    {
        var order = new int[items.Count];
        for (var i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        Array.Sort(order, new IndexComparer<TItem, TKey>(items, key, comparer, descending));

        return order;
    }

    // Breaking ties by position makes the order strict, so the unstable array sort yields the stable order.
    private sealed class IndexComparer<TItem, TKey>(IReadOnlyList<TItem> items, Func<TItem, TKey> key, IComparer<TKey> comparer, bool descending) : IComparer<int>
    {
        public int Compare(int x, int y)
        {
            var comparison = comparer.Compare(key(items[x]), key(items[y]));
            if (comparison == 0)
            {
                return x.CompareTo(y);
            }

            return descending == (comparison > 0) ? -1 : 1;
        }
    }
}
