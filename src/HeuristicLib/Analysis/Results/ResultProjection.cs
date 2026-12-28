using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>One table that an application publishes: its name, its columns and the analyzer whose result it reads.</summary>
/// <remarks>
/// The analyzers of the library create it with <c>ToTable</c>. Use <see cref="Create"/> for an analyzer of your own. It holds
/// functions, so it is no configuration and cannot be saved. The descriptions and pages it produces are data.
/// </remarks>
public abstract class ResultProjection
{
    private ResultProjection(string name)
    {
        Name = name;
    }

    public string Name { get; }

    internal abstract ResultDescription Describe(ObjectiveDirections objective);

    internal abstract Func<ResultCursor, ResultPage> Open(AlgorithmRun run, ObjectiveDirections objective);

    /// <summary>Publishes the result of an analyzer as a table.</summary>
    /// <param name="name">Unique among the results that are published together.</param>
    /// <param name="analyzer">The analyzer that the application attaches to its run.</param>
    /// <param name="rows">Reads rows from the analyzer's result, usually the result itself. Called once for each run.</param>
    /// <param name="columns">Creates the columns. Called for each problem and run, so return the same ones every time.</param>
    public static ResultProjection Create<TResult, TRow>(string name, IConfigurationNode<TResult> analyzer,
        Func<TResult, IRowSource<TRow>> rows, Func<ResultColumns<TRow>, IEnumerable<ResultColumn<TRow>>> columns)
        where TResult : class, IRunResult
    {
        return new Projection<TResult, TRow>(name, analyzer, rows, columns);
    }

    private sealed class Projection<TResult, TRow>(string name, IConfigurationNode<TResult> analyzer,
        Func<TResult, IRowSource<TRow>> rows, Func<ResultColumns<TRow>, IEnumerable<ResultColumn<TRow>>> columns) : ResultProjection(name)
        where TResult : class, IRunResult
    {
        internal override ResultDescription Describe(ObjectiveDirections objective)
        {
            return new(Name, [.. columns(new(objective)).Select(column => column.Description)]);
        }

        internal override Func<ResultCursor, ResultPage> Open(AlgorithmRun run, ObjectiveDirections objective)
        {
            var source = rows(run.Result(analyzer));
            ImmutableArray<ResultColumn<TRow>> opened = [.. columns(new(objective))];
            // Tells the cursors of this table from those of any other, also after a restart of the program.
            var table = System.Random.Shared.NextInt64(1, long.MaxValue);
            return since =>
            {
                var known = since.Table == table ? since : default;
                var slice = source.Read(known);
                if (slice.Keep < 0 || slice.Keep > known.Rows || slice.Version < 0)
                    throw new InvalidOperationException(
                        $"The rows of the result '{Name}' keep more than the reader has or have a negative version.");
                var next = new ResultCursor(slice.Keep + slice.Rows.Count, slice.Version) { Table = table };
                return new(slice.Keep, next, [.. opened.Select(column => column.Read(slice.Rows))]);
            };
        }
    }
}
