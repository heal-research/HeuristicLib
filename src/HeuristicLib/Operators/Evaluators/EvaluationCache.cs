using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Operators;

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
    // With a limit, changed only under the lock, together with the order. Lookups read it without the lock.
    private readonly ConcurrentDictionary<TKey, LinkedListNode<(TKey Key, ObjectiveVector Value)>> entries = [];
    private readonly LinkedList<(TKey Key, ObjectiveVector Value)> leastRecentlyUsedFirst = [];
    private readonly long? sizeLimit;

    public EvaluationCache(long? sizeLimit = null)
    {
#pragma warning disable S3236 // the exception names the parameter, not the expression
        ArgumentOutOfRangeException.ThrowIfNegative(sizeLimit.GetValueOrDefault(), nameof(sizeLimit));
#pragma warning restore S3236
        this.sizeLimit = sizeLimit;
    }

    public bool TryGet(TKey key, [NotNullWhen(true)] out ObjectiveVector? value)
    {
        if (!entries.TryGetValue(key, out var entry))
        {
            value = null;
            return false;
        }

        if (sizeLimit is not null)
            MarkAsUsed(entry);
        value = entry.Value.Value;
        return true;
    }

    public void Set(TKey key, ObjectiveVector value)
    {
        if (sizeLimit == 0)
            return;

        // Without a limit nothing is replaced, so the entries need neither an order nor the lock.
        if (sizeLimit is null)
        {
            entries[key] = new((key, value));
            return;
        }

        lock (sync)
        {
            if (entries.TryGetValue(key, out var previous))
            {
                leastRecentlyUsedFirst.Remove(previous);
            }
            else if (leastRecentlyUsedFirst.Count >= sizeLimit)
            {
                entries.TryRemove(leastRecentlyUsedFirst.First!.Value.Key, out _);
                leastRecentlyUsedFirst.RemoveFirst();
            }

            entries[key] = leastRecentlyUsedFirst.AddLast((key, value));
        }
    }

    public void Clear()
    {
        lock (sync)
        {
            entries.Clear();
            leastRecentlyUsedFirst.Clear();
        }
    }

    private void MarkAsUsed(LinkedListNode<(TKey Key, ObjectiveVector Value)> entry)
    {
        lock (sync)
        {
            // Nothing follows the newest entry, nor one that another caller has removed since the lookup.
            if (entry.Next is null)
                return;
            leastRecentlyUsedFirst.Remove(entry);
            leastRecentlyUsedFirst.AddLast(entry);
        }
    }
}
