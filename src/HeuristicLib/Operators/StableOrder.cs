namespace HEAL.HeuristicLib.Operators;

/// <summary>
/// Takes the leading items of a stable sort for operators that rank a population on every call. The result equals
/// <c>OrderBy(key, comparer).Take(count)</c>, or <c>OrderByDescending</c> when descending: items with equal keys keep
/// their original order.
/// </summary>
/// <remarks>
/// A single item is found by a linear scan. Longer results use the partial quicksort that LINQ applies to
/// <c>OrderBy(...).Take(count)</c>, without LINQ's copy of the items and its result list. Exceptions from the comparer
/// propagate unchanged.
/// </remarks>
internal static class StableOrder
{
    public static TItem[] Take<TItem, TKey>(IReadOnlyList<TItem> items, Func<TItem, TKey> key, IComparer<TKey> comparer, int count, bool descending = false)
    {
        var length = Math.Clamp(count, 0, items.Count);
        if (length == 0)
        {
            return [];
        }

        var taken = new TItem[length];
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

        var positions = SortedPositions(items, key, comparer, descending, length);

        return positions.Length == length ? positions : positions[..length];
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

        var positions = SortedPositions(items, key, comparer, descending, destination.Length);
        for (var i = 0; i < destination.Length; i++)
        {
            destination[i] = items[positions[i]];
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

    // Returns all positions, of which the first length are in order. The positions move as plain integers, so the sort
    // writes no references after the keys are read.
    private static int[] SortedPositions<TItem, TKey>(IReadOnlyList<TItem> items, Func<TItem, TKey> key, IComparer<TKey> comparer, bool descending, int length)
    {
        var sort = new PositionSort<TKey>(new TKey[items.Count], new int[items.Count], comparer, descending);
        for (var i = 0; i < items.Count; i++)
        {
            sort.Keys[i] = key(items[i]);
            sort.Positions[i] = i;
        }

        sort.Sort(0, items.Count - 1, length - 1);

        return sort.Positions;
    }

    // Orders positions by key and then by position, which makes the order strict and the unstable quicksort stable.
    private readonly struct PositionSort<TKey>(TKey[] keys, int[] positions, IComparer<TKey> comparer, bool descending)
    {
        public TKey[] Keys { get; } = keys;
        public int[] Positions { get; } = positions;

        // Sorts positions[left..right] as far as it reaches into positions[0..last].
        public void Sort(int left, int right, int last)
        {
            while (left < right)
            {
                // Hoare partition around the middle position; the pivot stops both scans.
                var i = left;
                var j = right;
                var pivot = Positions[i + ((j - i) >> 1)];
                do
                {
                    while (Compare(pivot, Positions[i]) > 0)
                    {
                        i++;
                    }

                    while (Compare(pivot, Positions[j]) < 0)
                    {
                        j--;
                    }

                    if (i > j)
                    {
                        break;
                    }

                    (Positions[i], Positions[j]) = (Positions[j], Positions[i]);
                    i++;
                    j--;
                }
                while (i <= j);

                // Now positions[left..j] precede positions[i..right], and anything between them is in place. Recurse
                // into the smaller part that is still needed and continue with the other.
                if (last < i)
                {
                    right = j;
                }
                else if (j - left < right - i)
                {
                    Sort(left, j, last);
                    left = i;
                }
                else
                {
                    Sort(i, right, last);
                    right = j;
                }
            }
        }

        private int Compare(int x, int y)
        {
            var comparison = comparer.Compare(Keys[x], Keys[y]);
            if (comparison == 0)
            {
                return x.CompareTo(y);
            }

            return descending == (comparison > 0) ? -1 : 1;
        }
    }
}
