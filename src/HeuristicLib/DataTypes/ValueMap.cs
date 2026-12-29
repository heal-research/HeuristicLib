using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib;

/// <summary>
/// An immutable map with unordered structural equality. Two maps are equal when they hold the same keys with equal
/// values, compared with the default equality comparers, regardless of the order in which the entries were added.
/// </summary>
/// <remarks>
/// The default value is indistinguishable from an empty map. Enumeration order is unspecified. The hash code is
/// computed on demand and never cached.
/// </remarks>
[CollectionBuilder(typeof(ValueMap), nameof(ValueMap.Create))]
public readonly struct ValueMap<TKey, TValue>
    : IEquatable<ValueMap<TKey, TValue>>, IEnumerable<(TKey Key, TValue Value)>
    where TKey : notnull
{
    private readonly ImmutableDictionary<TKey, TValue>? items;

    /// <remarks><paramref name="items"/> must use the default key and value comparers.</remarks>
    internal ValueMap(ImmutableDictionary<TKey, TValue> items)
    {
        this.items = items;
    }

    private ImmutableDictionary<TKey, TValue> Items => items ?? ImmutableDictionary<TKey, TValue>.Empty;

    public static ValueMap<TKey, TValue> Empty => default;

    public int Count => Items.Count;

    public bool IsEmpty => Items.IsEmpty;

    public TValue this[TKey key] => Items[key];

    public bool ContainsKey(TKey key) => Items.ContainsKey(key);

    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value) => Items.TryGetValue(key, out value);

    /// <summary>Returns a map in which <paramref name="key"/> maps to <paramref name="value"/>.</summary>
    // Replacing a value directly would compare it with the new one, and deeply nested values can overflow the stack.
    public ValueMap<TKey, TValue> SetItem(TKey key, TValue value) => new(Items.Remove(key).Add(key, value));

    /// <summary>Returns a map without <paramref name="key"/>, or an equal map when the key is absent.</summary>
    public ValueMap<TKey, TValue> Remove(TKey key) => new(Items.Remove(key));

    public IEnumerator<(TKey Key, TValue Value)> GetEnumerator() => new Enumerator(Items.GetEnumerator());

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(ValueMap<TKey, TValue> other)
    {
        if (ReferenceEquals(items, other.items))
            return true;

        var left = Items;
        var right = other.Items;
        if (left.Count != right.Count)
            return false;

        var valueComparer = EqualityComparer<TValue>.Default;
        foreach (var pair in left)
        {
            if (!right.TryGetValue(pair.Key, out var value) || !valueComparer.Equals(pair.Value, value))
                return false;
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is ValueMap<TKey, TValue> other && Equals(other);

    // Summing the entry hashes makes the result independent of enumeration order.
    public override int GetHashCode()
    {
        var hash = 0;
        foreach (var pair in Items)
            hash = unchecked(hash + HashCode.Combine(pair.Key, pair.Value));
        return hash;
    }

    private sealed class Enumerator(ImmutableDictionary<TKey, TValue>.Enumerator inner) : IEnumerator<(TKey Key, TValue Value)>
    {
        private ImmutableDictionary<TKey, TValue>.Enumerator inner = inner;

        public (TKey Key, TValue Value) Current
        {
            get
            {
                var current = inner.Current;
                return (current.Key, current.Value);
            }
        }

        object IEnumerator.Current => Current;
        public bool MoveNext() => inner.MoveNext();
        public void Reset() => inner.Reset();
        public void Dispose() => inner.Dispose();
    }

    public static bool operator ==(ValueMap<TKey, TValue> left, ValueMap<TKey, TValue> right) => left.Equals(right);

    public static bool operator !=(ValueMap<TKey, TValue> left, ValueMap<TKey, TValue> right) => !left.Equals(right);
}

public static class ValueMap
{
    /// <summary>
    /// Creates a value map from a snapshot of <paramref name="entries"/>.
    /// </summary>
    /// <exception cref="ArgumentException">Two entries have the same key, even with equal values.</exception>
    public static ValueMap<TKey, TValue> Create<TKey, TValue>(params ReadOnlySpan<(TKey Key, TValue Value)> entries)
        where TKey : notnull
    {
        var builder = ImmutableDictionary.CreateBuilder<TKey, TValue>();
        foreach (var (key, value) in entries)
        {
            if (!builder.TryAdd(key, value))
            {
                throw new ArgumentException($"Duplicate key '{key}'.", nameof(entries));
            }
        }

        return new(builder.ToImmutable());
    }
}
