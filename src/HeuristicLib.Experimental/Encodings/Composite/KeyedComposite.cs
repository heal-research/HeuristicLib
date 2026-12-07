using System.Collections.Immutable;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>
/// An immutable composite candidate whose components are read and replaced by <see cref="ComponentKey{TComponent, TComponentSearchSpace}"/>.
/// </summary>
/// <remarks>
/// Combines any number of representations without a candidate type of its own; its search space is a
/// <see cref="KeyedCompositeSpace"/>. Two keyed composites are equal when they hold equal components under the same keys,
/// whatever order the components were added in. A composite record of one's own names its components statically
/// instead, so a component it does not have is a compile error rather than an error when a run is built.
/// </remarks>
public sealed class KeyedComposite : IEquatable<KeyedComposite>
{
    private readonly ImmutableDictionary<IComponentKey, object?> components;

    private KeyedComposite(ImmutableDictionary<IComponentKey, object?> components)
    {
        this.components = components;
    }

    public static KeyedComposite Empty { get; } = new(ImmutableDictionary<IComponentKey, object?>.Empty);

    /// <summary>The number of components.</summary>
    public int Count => components.Count;

    /// <exception cref="KeyNotFoundException">The composite has no component <paramref name="key"/>.</exception>
    public TComponent Get<TComponent, TComponentSearchSpace>(ComponentKey<TComponent, TComponentSearchSpace> key)
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        if (!TryGet(key, out var component))
        {
            throw new KeyNotFoundException($"The composite has no component {key.Name}.");
        }

        return component;
    }

    public bool TryGet<TComponent, TComponentSearchSpace>(ComponentKey<TComponent, TComponentSearchSpace> key, out TComponent component)
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        // A key stores only values of its component type, null included.
        if (components.TryGetValue(key, out var value))
        {
            component = (TComponent)value!;
            return true;
        }

        component = default!;
        return false;
    }

    /// <summary>Returns this composite with <paramref name="component"/> under <paramref name="key"/>, added or replaced.</summary>
    public KeyedComposite With<TComponent, TComponentSearchSpace>(ComponentKey<TComponent, TComponentSearchSpace> key, TComponent component)
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        return new KeyedComposite(components.SetItem(key, component));
    }

    public bool Equals(KeyedComposite? other)
    {
        return other is not null
               && components.Count == other.components.Count
               && components.All(pair => other.components.TryGetValue(pair.Key, out var value) && Equals(pair.Value, value));
    }

    public override bool Equals(object? obj) => Equals(obj as KeyedComposite);

    public override int GetHashCode()
    {
        return components.Aggregate(0, (hash, pair) => hash ^ HashCode.Combine(pair.Key, pair.Value));
    }

    public override string ToString()
    {
        return $"{{ {string.Join(", ", components.OrderBy(pair => pair.Key.Name, StringComparer.Ordinal).Select(pair => $"{pair.Key.Name} = {pair.Value}"))} }}";
    }
}
