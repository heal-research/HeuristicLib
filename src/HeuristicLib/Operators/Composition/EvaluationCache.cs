using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace HEAL.HeuristicLib.Composition;

/// <summary>
/// A typed evaluation store with an optional entry count limit. A new entry at the limit replaces the least recently used one.
/// </summary>
/// <remarks>
/// Finding an entry and setting it both count as a use. The kept entries depend only on the order of the calls, so the
/// same sequence of calls always finds the same entries. Storage is safe for concurrent callers, but their order can
/// differ between runs and with it the kept entries. Concurrent misses may evaluate twice. Participants must agree on
/// key interpretation and evaluation semantics, and a key must not change while it is stored.
/// </remarks>
public sealed class EvaluationCache<TKey> where TKey : notnull
{
    private readonly Lock sync = new();
    // Without a limit, values are stored directly without LRU node overhead or locking.
    private readonly ConcurrentDictionary<TKey, ObjectiveVector>? unboundedEntries;
    // With a limit, mutated only under the lock together with the LRU list; lookups read it without the lock.
    // Nodes are never mutated after insertion so lock-free readers always see the value belonging to their key.
    private readonly ConcurrentDictionary<TKey, LinkedListNode<(TKey Key, ObjectiveVector Value)>>? boundedEntries;
    private readonly LinkedList<(TKey Key, ObjectiveVector Value)>? leastRecentlyUsedFirst;
    private readonly long? sizeLimit;

    public EvaluationCache(long? sizeLimit = null)
    {
#pragma warning disable S3236 // the exception names the parameter, not the expression
        ArgumentOutOfRangeException.ThrowIfNegative(sizeLimit.GetValueOrDefault(), nameof(sizeLimit));
#pragma warning restore S3236
        this.sizeLimit = sizeLimit;
        if (sizeLimit is null)
        {
            unboundedEntries = new();
        }
        else if (sizeLimit > 0)
        {
            boundedEntries = new();
            leastRecentlyUsedFirst = new();
        }
    }

    public bool TryGet(TKey key, [NotNullWhen(true)] out ObjectiveVector? value)
    {
        if (sizeLimit == 0)
        {
            value = null;
            return false;
        }

        if (unboundedEntries is not null)
            return unboundedEntries.TryGetValue(key, out value);

        if (!boundedEntries!.TryGetValue(key, out var entry))
        {
            value = null;
            return false;
        }

        MarkAsUsed(entry);
        value = entry.Value.Value;
        return true;
    }

    public void Set(TKey key, ObjectiveVector value)
    {
        if (sizeLimit == 0)
            return;

        if (unboundedEntries is not null)
        {
            unboundedEntries[key] = value;
            return;
        }

        lock (sync)
            SetBoundedUnderLock(key, value);
    }

    internal void SetBatch(List<TKey> keys, IReadOnlyList<ObjectiveVector> values)
    {
        if (sizeLimit == 0 || keys.Count == 0)
            return;

        if (unboundedEntries is not null)
        {
            for (var i = 0; i < keys.Count; i++)
                unboundedEntries[keys[i]] = values[i];
            return;
        }

        lock (sync)
        {
            for (var i = 0; i < keys.Count; i++)
                SetBoundedUnderLock(keys[i], values[i]);
        }
    }

    public void Clear()
    {
        if (unboundedEntries is not null)
        {
            unboundedEntries.Clear();
            return;
        }

        if (boundedEntries is null)
            return;

        lock (sync)
        {
            boundedEntries.Clear();
            leastRecentlyUsedFirst!.Clear();
        }
    }

    private void SetBoundedUnderLock(TKey key, ObjectiveVector value)
    {
        var entries = boundedEntries!;
        var lru = leastRecentlyUsedFirst!;

        if (entries.TryGetValue(key, out var previous))
        {
            lru.Remove(previous);
        }
        else if (lru.Count >= sizeLimit)
        {
            entries.TryRemove(lru.First!.Value.Key, out _);
            lru.RemoveFirst();
        }

        entries[key] = lru.AddLast((key, value));
    }

    private void MarkAsUsed(LinkedListNode<(TKey Key, ObjectiveVector Value)> entry)
    {
        lock (sync)
        {
            // Nothing follows the newest entry, nor one that another caller has removed since the lookup.
            if (entry.Next is null)
                return;
            leastRecentlyUsedFirst!.Remove(entry);
            leastRecentlyUsedFirst.AddLast(entry);
        }
    }
}
