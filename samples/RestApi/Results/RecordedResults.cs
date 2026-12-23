using HEAL.HeuristicLib.RealVectors;



namespace HEAL.HeuristicLib.Samples.RestApi;

/// <summary>The analyses that this host attaches to every run, and their results in a form for clients.</summary>
/// <remarks>
/// The host chooses them, not the client. An analyzer holds functions, so a configuration document cannot describe it. The
/// traces synchronize recording and reading, so clients can read them while the run writes.
/// </remarks>
public sealed class RecordedResults
{
    private readonly BestSoFarCurve<RealVector> best;
    private readonly ValueArray<LiveTable> tables;

    private RecordedResults(BestSoFarCurve<RealVector> best, ValueArray<LiveTable> tables)
    {
        this.best = best;
        this.tables = tables;
    }

    /// <summary>The results that grow during the run, in the order in which a progress stream numbers them.</summary>
    public ValueArray<LiveTable> Tables => tables;

    /// <summary>Creates a run with the analyses attached.</summary>
    /// <param name="algorithm">The algorithm to observe.</param>
    /// <param name="objective">The direction in which the problem's single objective improves.</param>
    /// <param name="createRun">Creates the run with the given analyses.</param>
    public static (TRun Run, RecordedResults Results) Attach<TRun>(
        IAlgorithm<RealVector, PopulationState<RealVector>> algorithm,
        ObjectiveDirection objective,
        Func<IReadOnlyList<ISubstitution>, TRun> createRun)
        where TRun : AlgorithmRun
    {
        var bestSoFar = Analyzer.BestSoFar<RealVector>();
        var evaluations = bestSoFar.Evaluations.Clock;
        var populationQuality = algorithm.Iterations.TracePopulationQuality([evaluations]);

        var run = createRun([populationQuality, bestSoFar]);
        var curve = run.Result(bestSoFar);
        var population = run.Result(populationQuality);

        var evaluationsColumn = new ResultColumn("evaluations", ColumnType.Integer);
        var bestTable = new LiveTable(
            "best-quality",
            [evaluationsColumn, new ResultColumn("quality", ColumnType.Real, objective)],
            () => curve.Count,
            first => [.. curve.Skip(first).Select(point => (ValueArray<object>)[point.Evaluations, point.Value[0]])]);
        var populationTable = new LiveTable(
            "population-quality",
            [
                evaluationsColumn,
                new ResultColumn("best", ColumnType.Real, objective),
                new ResultColumn("median", ColumnType.Real, objective),
                new ResultColumn("worst", ColumnType.Real, objective)
            ],
            () => population.SampleCount,
            first => [.. population.Skip(first).Select(entry => (ValueArray<object>)
                [entry.At(evaluations), entry.Value.Best[0], entry.Value.Median[0], entry.Value.Worst[0]])]);

        return (run, new RecordedResults(curve, [bestTable, populationTable]));
    }

    public ValueArray<Result> Snapshot()
    {
        return [.. tables.Select(table => table.Snapshot()), BestSolution()];
    }

    public Result? Find(string name)
    {
        return name == BestSolutionName ? BestSolution() : tables.FirstOrDefault(table => table.Name == name)?.Snapshot();
    }

    private const string BestSolutionName = "best-solution";

    private ResultValue BestSolution()
    {
        return best.Latest is BestSoFarPoint<RealVector> point
            ? new ResultValue(BestSolutionName, nameof(RealVector), point.Candidate.ToArray(), [.. point.Value])
            : new ResultValue(BestSolutionName, nameof(RealVector), null, null);
    }
}
