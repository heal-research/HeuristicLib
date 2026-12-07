using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>Names one component of a <see cref="KeyedComposite"/>.</summary>
public interface IComponentKey
{
    string Name { get; }
}

/// <summary>
/// A component of a <see cref="KeyedComposite"/>, found by its name and its component and search space types.
/// </summary>
/// <remarks>
/// Declare each key once, for example as a static field, and use it to build the search space, to read the component in
/// the problem and to lift operators onto it. Keys with the same name but other types are different keys, which a
/// <see cref="KeyedCompositeSpace"/> rejects.
/// </remarks>
public sealed record ComponentKey<TComponent, TComponentSearchSpace>(string Name) : IComponentKey, ICandidateComponent<KeyedComposite, KeyedCompositeSpace, TComponent, TComponentSearchSpace>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    /// <exception cref="ArgumentException">The name is empty or white space.</exception>
    public string Name { get; } = string.IsNullOrWhiteSpace(Name) ? throw new ArgumentException("A component key needs a name.", nameof(Name)) : Name;

    public TComponent Get(KeyedComposite composite) => composite.Get(this);

    public KeyedComposite With(KeyedComposite composite, TComponent component) => composite.With(this, component);

    public TComponentSearchSpace SearchSpace(KeyedCompositeSpace searchSpace) => searchSpace.Get(this);
}
