using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>One run's accumulated state.</summary>
/// <remarks>Updates are serialized. Reading <see cref="Value"/> while the run writes to it is the state type's concern.</remarks>
public sealed class Aggregate<TState> : IRunResult where TState : class
{
    internal Aggregate(TState value)
    {
        Value = value;
    }

    /// <summary>The live state, without a copy; read after execution unless the state supports concurrent reads.</summary>
    public TState Value { get; }

    internal Lock Sync { get; } = new();
}

/// <summary>Accumulates observations from one or several sources into independent state for each run.</summary>
/// <remarks>This analyzer holds delegates, so a configuration it is placed in is not serializable. Updates are serialized per result.</remarks>
public sealed class AggregateAnalyzer<TObservation, TState> : Analyzer<Aggregate<TState>>, IObservationReceiver<TObservation>
    where TState : class
{
    // The wrapper that holds a placed analyzer says what it observes, so this is not a parameter.
#pragma warning disable HLib0004
    private readonly ValueArray<ObservationSource<TObservation>> sources;
#pragma warning restore HLib0004

    private Func<TState> Create { get; }

    private Action<TState, TObservation> Update { get; }

    internal AggregateAnalyzer(IReadOnlyList<ObservationSource<TObservation>> sources, Func<TState> create, Action<TState, TObservation> update)
    {
        this.sources = [.. sources.DistinctBy(static source => source.Configuration, ReferenceEqualityComparer.Instance)];
        if (this.sources.Count == 0)
            throw new InvalidOperationException("An aggregate analyzer requires at least one observation source.");
        Create = create;
        Update = update;
    }

    /// <summary>The functions. A walk does not enter them, and a document cannot store them.</summary>
    public static SettingParameter<AggregateAnalyzer<TObservation, TState>, Func<TState>> CreateParameter { get; } =
        new(nameof(Create), static aggregate => aggregate.Create, static (aggregate, value) => new(aggregate.sources, value, aggregate.Update));

    /// <inheritdoc cref="CreateParameter"/>
    public static SettingParameter<AggregateAnalyzer<TObservation, TState>, Action<TState, TObservation>> UpdateParameter { get; } =
        new(nameof(Update), static aggregate => aggregate.Update, static (aggregate, value) => new(aggregate.sources, aggregate.Create, value));

    public static IReadOnlyList<IParameter> Parameters { get; } = [CreateParameter, UpdateParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;

    protected override IReadOnlyList<ISubstitution> CreateSubstitutions() =>
        [.. sources.Select(source => source.RecordingInto(this))];

    /// <inheritdoc/>
    public override Aggregate<TState> CreateExecutionNode(ResolutionScope scope) => new(Create());

    /// <inheritdoc/>
    public Action<TObservation> CreateRecorder(RunResults results)
    {
        var result = results.Result(this);
        return observation =>
        {
            lock (result.Sync)
                Update(result.Value, observation);
        };
    }
}
