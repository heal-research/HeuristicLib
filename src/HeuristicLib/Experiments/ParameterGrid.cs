using System.Diagnostics;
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

    /// <summary>Lists the path, parameter and values for each dimension in declaration order. The parameter is the descriptor the prototype declares; lambda dimensions report a null path and parameter, and a path varied twice appears once per dimension.</summary>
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
    /// wherever the graph holds it. Vary a configuration before the parameters inside it: an earlier dimension that replaces
    /// a configuration on the path decides whether the path still resolves, and a later one discards the value set here. A
    /// path that does not resolve fails the parameter candidate. Numbers convert as they do for <c>WithParameterValue</c>, so
    /// integers fit a real parameter. Trial settings hold the converted value and label the dimension with the path as
    /// <see cref="ParameterPath{TRoot, TValue}.Text"/> writes it, so <c>Algorithms[00]</c> becomes <c>Algorithms[0]</c>.
    /// </remarks>
    /// <exception cref="ArgumentException">The path does not name a parameter of the prototype, or the values are empty or do not fit its type.</exception>
    public ParameterGrid<TCandidate, TAlgorithm, TSearchState> VaryBy<TValue>(string path, IReadOnlyList<TValue> values)
    {
        var steps = ParameterPathResolution.Parse(path);
        var target = ParameterPathResolution.Resolve(Prototype, path, steps);
        var snapshot = SnapshotValues(values, $"parameter '{path}'");
        foreach (var value in snapshot)
            ParameterPathResolution.Fit(target, value, path);
        return AddDimension(new PathDimension<TAlgorithm, TValue>(ParameterPathResolution.Format(steps), steps, target.Parameter, snapshot));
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

        // Each setting reads its descriptor and value from the decoded algorithm, where a later dimension may have replaced
        // the configuration that declares it.
        var settings = StoredDimensions
            .Where(dimension => dimension.Path is not null)
            .DistinctBy(dimension => dimension.Path, StringComparer.Ordinal)
            .Select(dimension => dimension.Setting(algorithm))
            .ToImmutableArray();
        return (algorithm, settings);
    }
}

internal abstract record ParameterGridDimension<TAlgorithm>
{
    internal abstract int Count { get; }
    internal virtual string? Path => null;
    internal virtual IParameter? Parameter => null;
    internal virtual ParameterValue Setting(TAlgorithm algorithm) => throw new UnreachableException();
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
    internal override ParameterValue Setting(TAlgorithm algorithm) => new(Path, Descriptor, Descriptor.GetValue(algorithm));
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
    internal override ParameterValue Setting(TAlgorithm algorithm)
    {
        var target = ParameterPathResolution.Resolve(algorithm, Text, Steps);
        return new(Text, target.Parameter, target.Value);
    }
    internal override ValueArray<object?> BoxedValues => Values.Select(value => (object?)value).ToValueArray();
    internal override TAlgorithm Apply(TAlgorithm algorithm, int index) => ParameterPathResolution.With(algorithm, Text, Steps, Values[index]);
}
