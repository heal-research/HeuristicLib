using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>
/// The product of the search spaces of a <see cref="KeyedComposite"/>'s components: a member has exactly the space's
/// components, each in its own search space.
/// </summary>
/// <remarks>
/// Build it from <see cref="Empty"/> with <see cref="With{TComponent, TComponentSearchSpace}"/>. Every component is an
/// ordinary <see cref="ICandidateComponent{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>, so operators
/// lift onto a key with <c>On(key)</c>, keys nest with <c>Then</c>, and creators combine with
/// <see cref="ComponentwiseCreator"/>. One space type serves every keyed composite, so an operator lifted onto a key the
/// space does not have fails when the run is built, naming the key.
/// </remarks>
public sealed record KeyedCompositeSpace : ICompositeSearchSpace<KeyedComposite>
{
    // Ordered by name, so equality does not depend on the order the components were added in.
    private readonly ValueArray<IEntry> entries;

    private KeyedCompositeSpace(ValueArray<IEntry> entries)
    {
        this.entries = entries;
    }

    public static KeyedCompositeSpace Empty { get; } = new([]);

    /// <summary>The keys of the components, ordered by name.</summary>
    public IReadOnlyList<IComponentKey> Keys => [.. entries.Select(entry => entry.Key)];

    /// <summary>Returns this space with a component <paramref name="key"/> in <paramref name="searchSpace"/>, added or replaced.</summary>
    /// <exception cref="ArgumentException">The space has a component of the same name under a key of other types.</exception>
    public KeyedCompositeSpace With<TComponent, TComponentSearchSpace>(ComponentKey<TComponent, TComponentSearchSpace> key, TComponentSearchSpace searchSpace)
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        if (entries.Any(entry => entry.Key.Name == key.Name && !Equals(entry.Key, key)))
        {
            throw new ArgumentException($"The search space already has a component {key.Name} of other types.", nameof(key));
        }

        return new KeyedCompositeSpace([.. entries.Where(entry => !Equals(entry.Key, key)).Append(new Entry<TComponent, TComponentSearchSpace>(key, searchSpace)).OrderBy(entry => entry.Key.Name, StringComparer.Ordinal)]);
    }

    /// <exception cref="KeyNotFoundException">The space has no component <paramref name="key"/>.</exception>
    public TComponentSearchSpace Get<TComponent, TComponentSearchSpace>(ComponentKey<TComponent, TComponentSearchSpace> key)
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        var entry = entries.OfType<Entry<TComponent, TComponentSearchSpace>>().FirstOrDefault(entry => Equals(entry.Key, key));
        if (entry is null)
        {
            throw new KeyNotFoundException($"The search space has no component {key.Name}; it has {string.Join(", ", entries.Select(other => other.Key.Name))}.");
        }

        return entry.SearchSpace;
    }

    public bool Contains(KeyedComposite candidate)
    {
        return candidate.Count == entries.Count && entries.All(entry => entry.Contains(candidate));
    }

    public ValueArray<ICandidateInvariant<KeyedComposite>> Invariants => [.. entries.SelectMany(entry => entry.Invariants(this))];

    public IReadOnlyList<object> Components => [.. entries.Select(entry => entry.Key)];

    public KeyedComposite Compose(ComponentValues<KeyedComposite> components)
    {
        return entries.Aggregate(KeyedComposite.Empty, (composite, entry) => entry.Compose(components, composite));
    }

    public override string ToString()
    {
        return $"{nameof(KeyedCompositeSpace)} {{ {string.Join(", ", entries.Select(entry => entry.ToString()))} }}";
    }

    private interface IEntry
    {
        IComponentKey Key { get; }

        bool Contains(KeyedComposite candidate);

        IEnumerable<ICandidateInvariant<KeyedComposite>> Invariants(KeyedCompositeSpace searchSpace);

        KeyedComposite Compose(ComponentValues<KeyedComposite> components, KeyedComposite composite);
    }

    private sealed record Entry<TComponent, TComponentSearchSpace>(ComponentKey<TComponent, TComponentSearchSpace> Key, TComponentSearchSpace SearchSpace) : IEntry
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        IComponentKey IEntry.Key => Key;

        public bool Contains(KeyedComposite candidate) => candidate.TryGet(Key, out var component) && SearchSpace.Contains(component);

        public IEnumerable<ICandidateInvariant<KeyedComposite>> Invariants(KeyedCompositeSpace searchSpace) => Key.Invariants(searchSpace);

        public KeyedComposite Compose(ComponentValues<KeyedComposite> components, KeyedComposite composite) => composite.With(Key, components.Get(Key));

        public override string ToString() => $"{Key.Name}: {SearchSpace}";
    }
}
