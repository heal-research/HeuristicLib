using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Experiments;

/// <summary>An algorithm prototype and its ordered dimensions. A grid with no dimensions has the prototype as its only parameter candidate.</summary>
public sealed record ParameterGrid<TCandidate, TAlgorithm, TSearchState>
    where TAlgorithm : class, IAlgorithm<TCandidate, TSearchState>
    where TSearchState : class, ISearchState
{
    private ValueArray<ParameterGridDimension<TAlgorithm>> StoredDimensions { get; init; }

    /// <summary>The configuration to which the grid applies each combination of dimension values.</summary>
    public TAlgorithm Prototype { get; }

    /// <summary>Lists the path, parameter and values for each dimension in declaration order. Lambda dimensions report a null path and parameter, and a path varied twice appears once per dimension.</summary>
    public ValueArray<(string? Path, IParameter? Parameter, ValueArray<object?> Values)> Dimensions =>
        StoredDimensions.Select(dimension => (dimension.Path, dimension.Parameter, Values: dimension.BoxedValues)).ToValueArray();

    internal ParameterGrid(TAlgorithm prototype)
    {
        Prototype = prototype;
    }

    /// <summary>Adds a dimension using a typed configurator. This dimension contributes no settings label.</summary>
    /// <exception cref="ArgumentException">The value list is empty.</exception>
    public ParameterGrid<TCandidate, TAlgorithm, TSearchState> VaryBy<TValue>(
        IReadOnlyList<TValue> values, Func<TAlgorithm, TValue, TAlgorithm> configurator)
    {
        var snapshot = SnapshotValues(values, "the lambda dimension");
        return AddDimension(new ConfiguratorDimension<TAlgorithm, TValue>(snapshot, configurator));
    }

    /// <summary>Adds a labelled dimension for the parameter a path names, such as <c>MutationRate</c> or <c>Selector.TournamentSize</c>.</summary>
    /// <remarks>
    /// The path is resolved against the prototype, and each value changes the configuration that declares the parameter
    /// wherever the graph holds it. An earlier dimension that replaces a configuration on the path decides whether the path
    /// still resolves; a value it cannot apply fails the parameter candidate.
    /// </remarks>
    /// <exception cref="ArgumentException">The path does not name a parameter of the prototype, or the values are empty or do not fit its type.</exception>
    public ParameterGrid<TCandidate, TAlgorithm, TSearchState> VaryBy<TValue>(string path, IReadOnlyList<TValue> values)
    {
        var steps = ParameterPathResolution.Parse(path);
        var target = ParameterPathResolution.Resolve(Prototype, path, steps);
        var snapshot = SnapshotValues(values, $"parameter '{path}'");
        if (snapshot.Any(value => target.Index is null ? !target.Parameter.AcceptsValue(value) : value is not IConfigurationNode entry || !target.Parameter.ValueType.IsInstanceOfType(entry)))
            throw new ArgumentException($"Values for parameter '{path}' must match its declared value type.", nameof(values));
        return AddDimension(new PathDimension<TAlgorithm, TValue>(path, steps, target.Parameter, snapshot));
    }

    internal static ValueArray<TValue> SnapshotValues<TValue>(IReadOnlyList<TValue> values, string label)
    {
        if (values.Count == 0)
            throw new ArgumentException($"Supply at least one value for {label}.", nameof(values));
        return values.ToValueArray();
    }

    internal ParameterGrid<TCandidate, TAlgorithm, TSearchState> AddDimension(ParameterGridDimension<TAlgorithm> dimension) =>
        this with { StoredDimensions = [.. StoredDimensions, dimension] };

    internal int ParameterCandidateCount => StoredDimensions.Aggregate(1, (count, dimension) => checked(count * dimension.Count));

    internal (TAlgorithm Algorithm, ImmutableArray<ParameterValue> Settings) Decode(int position, int parameterCandidateCount)
    {
        // Earlier dimensions vary more slowly. Apply them in declaration order.
        var stride = parameterCandidateCount;
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, stride);
        var algorithm = Prototype;
        foreach (var dimension in StoredDimensions)
        {
            stride /= dimension.Count;
            algorithm = dimension.Apply(algorithm, position / stride);
            position %= stride;
        }

        var settings = ImmutableArray.CreateBuilder<ParameterValue>();
        var labelled = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dimension in StoredDimensions)
        {
            if (dimension is { Path: string path, Parameter: IParameter parameter } && labelled.Add(path))
                settings.Add(new(path, parameter, dimension.Read(algorithm)));
        }

        return (algorithm, settings.ToImmutable());
    }
}

internal abstract record ParameterGridDimension<TAlgorithm>
{
    internal abstract int Count { get; }
    internal virtual string? Path => null;
    internal virtual IParameter? Parameter => null;
    internal virtual object? Read(TAlgorithm algorithm) => null;
    internal abstract ValueArray<object?> BoxedValues { get; }
    internal abstract TAlgorithm Apply(TAlgorithm algorithm, int index);
}

internal sealed record ConfiguratorDimension<TAlgorithm, TValue>(ValueArray<TValue> Values, Func<TAlgorithm, TValue, TAlgorithm> Configure)
    : ParameterGridDimension<TAlgorithm>
{
    internal override int Count => Values.Count;
    internal override ValueArray<object?> BoxedValues => Values.Select(value => (object?)value).ToValueArray();
    internal override TAlgorithm Apply(TAlgorithm algorithm, int index) => Configure(algorithm, Values[index]);
}

internal sealed record ParameterDimension<TAlgorithm, TValue>(IParameter Descriptor, ValueArray<TValue> Values)
    : ParameterGridDimension<TAlgorithm>
    where TAlgorithm : class, IConfigurationNode
{
    internal override int Count => Values.Count;
    internal override string Path => Descriptor.Name;
    internal override IParameter Parameter => Descriptor;
    internal override object? Read(TAlgorithm algorithm) => Descriptor.GetValue(algorithm);
    internal override ValueArray<object?> BoxedValues => Values.Select(value => (object?)value).ToValueArray();
    internal override TAlgorithm Apply(TAlgorithm algorithm, int index) => Descriptor.WithValue(algorithm, Values[index]);
}

internal sealed record PathDimension<TAlgorithm, TValue>(string Text, ValueArray<ParameterPathStep> Steps, IParameter Descriptor, ValueArray<TValue> Values)
    : ParameterGridDimension<TAlgorithm>
    where TAlgorithm : class, IConfigurationNode
{
    internal override int Count => Values.Count;
    internal override string Path => Text;
    internal override IParameter Parameter => Descriptor;
    internal override object? Read(TAlgorithm algorithm) => ParameterPathResolution.Read(algorithm, Text, Steps);
    internal override ValueArray<object?> BoxedValues => Values.Select(value => (object?)value).ToValueArray();
    internal override TAlgorithm Apply(TAlgorithm algorithm, int index) => ParameterPathResolution.With(algorithm, Text, Steps, Values[index], fit: false);
}
