using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>One run's accumulated state.</summary>
/// <remarks>
/// Updates are serialized. <see cref="Read"/> is safe during the run. Reading <see cref="Value"/> while the run writes to it is
/// the state type's concern.
/// </remarks>
public sealed class Aggregate<TState> : IRunResult where TState : class
{
    internal Aggregate(TState value)
    {
        Value = value;
    }

    /// <summary>The live state, without a copy; read after execution unless the state supports concurrent reads.</summary>
    public TState Value { get; }

    /// <summary>Reads the state between two updates.</summary>
    /// <remarks>Updates wait for the function, so only copy what is needed. Return nothing that a later update changes.</remarks>
    public TResult Read<TResult>(Func<TState, TResult> read)
    {
        lock (Sync)
            return read(Value);
    }

    internal Lock Sync { get; } = new();

    // Counts the updates. Read and written under the lock.
    internal long Updates { get; set; }
}

/// <summary>Accumulates observations from one or several sources into independent state for each run.</summary>
/// <remarks>This analyzer holds delegates, so a configuration it is placed in is not serializable. Updates are serialized per result.</remarks>
public sealed class AggregateAnalyzer<TObservation, TState> : Analyzer<Aggregate<TState>>, IObservationReceiver<TObservation>
    where TState : class
{
    // A walk does not enter the functions, and a document cannot store them.
    private static readonly IReadOnlyList<IParameter> Declared =
    [
        new SettingParameter<AggregateAnalyzer<TObservation, TState>, Func<TState>>(nameof(Create),
            static aggregate => aggregate.Create, static (aggregate, value) => new(aggregate.sources, value, aggregate.Update)),
        new SettingParameter<AggregateAnalyzer<TObservation, TState>, Action<TState, TObservation>>(nameof(Update),
            static aggregate => aggregate.Update, static (aggregate, value) => new(aggregate.sources, aggregate.Create, value))
    ];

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

    public IReadOnlyList<IParameter> GetParameters() => Declared;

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
            {
                try
                {
                    Update(result.Value, observation);
                }
                finally
                {
                    // An update that throws can still have changed the state.
                    result.Updates++;
                }
            }
        };
    }

    /// <summary>Publishes the state as a table. After an update, a reader receives all rows again.</summary>
    /// <param name="name">Unique among the results that are published together.</param>
    /// <param name="rows">Reads the rows from the state between two updates. The rows must not change with later updates.</param>
    /// <param name="columns">Creates the columns.</param>
    public ResultProjection ToTable<TRow>(string name, Func<TState, IEnumerable<TRow>> rows,
        Func<ResultColumns<TRow>, IEnumerable<ResultColumn<TRow>>> columns)
    {
        return ResultProjection.Create(name, this, result => new StateRows<TRow>(result, rows), columns);
    }

    internal sealed class StateRows<TRow>(Aggregate<TState> result, Func<TState, IEnumerable<TRow>> rows) : IRowSource<TRow>
    {
        // The rows of the latest state that was read, so that reading an unchanged state does not hold up the run.
        private (long Version, ImmutableArray<TRow> Rows)? latest;

        public RowSlice<TRow> Read(ResultCursor since)
        {
            return result.Read(state =>
            {
                if (latest?.Version != result.Updates)
                    latest = (result.Updates, [.. rows(state)]);
                var (version, present) = latest.Value;
                var keep = since.Version == version && since.Rows <= present.Length ? since.Rows : 0;
                return new RowSlice<TRow>(keep, version, [.. present.Skip(keep)]);
            });
        }
    }
}
