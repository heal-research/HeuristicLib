namespace HEAL.HeuristicLib.Worker;

/// <summary>The analyses that every run gets, and their results in the form that clients receive.</summary>
/// <remarks>
/// The program chooses them, not the client. An analyzer holds functions, so a configuration document cannot describe it. The
/// traces synchronize recording and reading, so another thread can read them while the run writes.
/// </remarks>
internal static class RecordedResults
{
    /// <summary>Describes the tables of a run without creating one.</summary>
    /// <param name="objective">The direction in which the problem's single objective improves.</param>
    public static ValueArray<TableDescription> DescribeTables(ObjectiveDirection objective)
    {
        var evaluations = new ResultColumn("evaluations", ColumnType.Integer);
        return
        [
            new TableDescription("best-quality", [evaluations, new ResultColumn("quality", ColumnType.Real, objective)]),
            new TableDescription("population-quality",
            [
                evaluations,
                new ResultColumn("best", ColumnType.Real, objective),
                new ResultColumn("median", ColumnType.Real, objective),
                new ResultColumn("worst", ColumnType.Real, objective)
            ])
        ];
    }

    /// <summary>Creates a run with the analyses attached.</summary>
    /// <param name="algorithm">The algorithm to observe.</param>
    /// <param name="objective">The direction in which the problem's single objective improves.</param>
    /// <param name="createRun">Creates the run with the given analyses.</param>
    public static (TRun Run, LiveResults Results) Attach<TCandidate, TRun>(
        IAlgorithm<TCandidate, PopulationState<TCandidate>> algorithm,
        ObjectiveDirection objective,
        Func<IReadOnlyList<ISubstitution>, TRun> createRun)
        where TRun : AlgorithmRun
    {
        var bestSoFar = Analyzer.BestSoFar<TCandidate>();
        var evaluations = bestSoFar.Evaluations.Clock;
        var populationQuality = algorithm.Iterations.TracePopulationQuality([evaluations], new ThinningRetention());

        var run = createRun([populationQuality, bestSoFar]);
        var curve = run.Result(bestSoFar);
        var population = run.Result(populationQuality);

        var tables = DescribeTables(objective);
        var bestTable = new LiveTable(
            tables[0].Name,
            () => curve.Count,
            first => [.. curve.Skip(first).Select(point => (ValueArray<object>)[point.Evaluations, point.Value[0]])]);
        var populationTable = new LiveTable(
            tables[1].Name,
            () => population.SampleCount,
            first => [.. population.Skip(first).Select(entry => (ValueArray<object>)
                [entry.At(evaluations), entry.Value.Best[0], entry.Value.Median[0], entry.Value.Worst[0]])]);

        return (run, new LiveResults([bestTable, populationTable], () => [ReadBestSolution()]));

        ResultValue ReadBestSolution()
        {
            return curve.Latest is BestSoFarPoint<TCandidate> point
                ? new ResultValue(ResultValue.BestSolution, typeof(TCandidate).Name, point.Candidate, [.. point.Value])
                : new ResultValue(ResultValue.BestSolution, typeof(TCandidate).Name, null, null);
        }
    }
}
