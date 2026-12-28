namespace HEAL.HeuristicLib;

/// <summary>
/// The tables that an application publishes for its runs on one problem, so that a program without access to the configuration
/// can read them.
/// </summary>
/// <remarks>
/// <para>
/// The application still passes the analyzers to <c>CreateRun</c>, in the order that its clocks need. The tables belong to one
/// problem, because it gives the objective columns their directions. Runs on several problems use one set for each and can
/// share the analyzers.
/// </para>
/// <para>
/// This is an addition to <c>run.Result(analyzer)</c>, which stays the way to read a result with its .NET types.
/// </para>
/// </remarks>
public sealed class ResultProjections
{
    private readonly IProblem problem;
    private readonly ValueArray<ResultProjection> projections;

    /// <param name="problem">The problem that the runs solve, matched by reference.</param>
    /// <param name="projections">The tables, in the order of <see cref="Descriptions"/>.</param>
    /// <exception cref="ArgumentException">Two tables or two columns of a table have the same name, or a table has no column.</exception>
    public ResultProjections(IProblem problem, params IReadOnlyList<ResultProjection> projections)
    {
        this.problem = problem;
        this.projections = projections.ToValueArray();
        Descriptions = [.. projections.Select(projection => projection.Describe(problem.Objective))];

        if (Repeated(Descriptions.Select(description => description.Name)) is string table)
            throw new ArgumentException($"Two results have the name '{table}'.", nameof(projections));
        foreach (var description in Descriptions)
        {
            if (description.Columns.Count == 0)
                throw new ArgumentException($"The result '{description.Name}' has no columns.", nameof(projections));
            if (Repeated(description.Columns.Select(column => column.Name)) is string column)
                throw new ArgumentException($"The result '{description.Name}' has two columns with the name '{column}'.",
                    nameof(projections));
        }

        static string? Repeated(IEnumerable<string> names) => names.GroupBy(name => name).FirstOrDefault(group => group.Count() > 1)?.Key;
    }

    /// <summary>What every run publishes. No run is needed to read it.</summary>
    public ValueArray<ResultDescription> Descriptions { get; }

    /// <summary>Opens the tables of one run, before, during or after its execution.</summary>
    /// <remarks>Open a run once and keep the returned object as long as programs read from it, because it issues their cursors.</remarks>
    /// <exception cref="ArgumentException">The run solves another problem.</exception>
    /// <exception cref="InvalidOperationException">The run's algorithm does not hold one of the analyzers.</exception>
    public PublishedResults Open<TCandidate, TSearchSpace, TProblem, TSearchState>(
        AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState> run)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
        where TSearchState : class, ISearchState
    {
        if (!ReferenceEquals(run.Problem, problem))
            throw new ArgumentException("The run solves another problem than the one these results are published for.", nameof(run));
        return new(Descriptions,
            projections.ToImmutableDictionary(projection => projection.Name, projection => projection.Open(run, problem.Objective)));
    }
}

/// <summary>The published tables of one run, which can be read from any thread at any time.</summary>
/// <remarks>
/// Each read returns one state of one table. Two reads are not from the same moment, so a table can be newer than one that was
/// read before it. Results stay readable after the run stops or fails, and they are complete once
/// <see cref="AlgorithmRun.LifecycleState"/> is final.
/// </remarks>
public sealed class PublishedResults
{
    private readonly ImmutableDictionary<string, Func<ResultCursor, ResultPage>> tables;

    internal PublishedResults(ValueArray<ResultDescription> descriptions,
        ImmutableDictionary<string, Func<ResultCursor, ResultPage>> tables)
    {
        Descriptions = descriptions;
        this.tables = tables;
    }

    public ValueArray<ResultDescription> Descriptions { get; }

    /// <summary>Returns what is new in a table since an earlier read.</summary>
    /// <remarks>An exception of a column's function reaches the caller. The run and the other tables continue.</remarks>
    /// <param name="name">The name of the table.</param>
    /// <param name="since">The <see cref="ResultPage.Next"/> of the reader's last page. The default reads the whole table.</param>
    /// <exception cref="KeyNotFoundException">No table has this name.</exception>
    public ResultPage Read(string name, ResultCursor since = default) => tables[name](since);
}
