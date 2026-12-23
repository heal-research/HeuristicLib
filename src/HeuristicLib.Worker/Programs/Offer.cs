using System.Globalization;
using System.Text.Json;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Worker;

/// <summary>A problem that a program offers, without its types.</summary>
internal interface IOffer
{
    string Name { get; }

    ProblemDescription Describe(ConfigurationCatalog catalog);

    Task<EndMessage> RunAsync(ConfigurationCatalog catalog, Job job, Action<IReadOnlyList<WorkerMessage>> send);
}

/// <summary>Knows every type that a run on the problem needs, so that nothing has to be looked up at run time.</summary>
/// <remarks>It covers the algorithms whose state is a <see cref="PopulationState{TCandidate}"/>.</remarks>
internal sealed class Offer<TProblem, TCandidate, TSearchSpace> : IOffer
    where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);
    private static readonly Type SearchType = typeof(IAlgorithm<TCandidate, PopulationState<TCandidate>>);

    private readonly Problem<TProblem, TCandidate, TSearchSpace> example;
    private readonly DataDescription? data;
    private readonly Func<JsonElement?, Problem<TProblem, TCandidate, TSearchSpace>> create;

    public Offer(string name, Problem<TProblem, TCandidate, TSearchSpace> example, DataDescription? data,
        Func<JsonElement?, Problem<TProblem, TCandidate, TSearchSpace>> create)
    {
        if (example.Objective.Directions.Length != 1)
            throw new ArgumentException($"The problem '{name}' has {example.Objective.Directions.Length} objectives. A worker supports one.");
        Name = name;
        this.example = example;
        this.data = data;
        this.create = create;
    }

    public string Name { get; }

    public ProblemDescription Describe(ConfigurationCatalog catalog)
    {
        var schema = catalog.ToJsonSchema(SearchType, ExecutionSignature.For<TSearchSpace, TProblem, PopulationState<TCandidate>>());
        return new ProblemDescription(
            Name,
            typeof(TCandidate).Name,
            [.. example.Objective.Directions],
            RecordedResults.DescribeTables(example.Objective.Directions[0]),
            JsonElement.Parse(schema),
            data);
    }

    public async Task<EndMessage> RunAsync(ConfigurationCatalog catalog, Job job, Action<IReadOnlyList<WorkerMessage>> send)
    {
        var problem = create(job.Data);
        if (!problem.Objective.Directions.SequenceEqual(example.Objective.Directions))
            throw new InvalidOperationException("The objective of the problem depends on its data, so it contradicts the description.");

        var (algorithm, report) = ConfiguredSearch.Build(catalog, job.Configuration, problem);
        if (algorithm is null)
            return new EndMessage(JobOutcome.Rejected, "The configuration is invalid.", JsonSerializer.SerializeToElement(report, WorkerJson.Options));

        var (run, results) = RecordedResults.Attach(algorithm, problem.Objective.Directions[0], analyses =>
            algorithm.CreateRun(problem, RandomNumberGenerator.Create(job.Seed), analyses));
        var limit = job.MaximumSeconds is double seconds ? Task.Delay(TimeSpan.FromSeconds(seconds)) : Task.Delay(Timeout.Infinite);
        var execution = Task.Run(() => run.Complete());

        var sender = new ResultSender(results, send);
        while (!execution.IsCompleted && !limit.IsCompleted)
        {
            await Task.WhenAny(execution, limit, Task.Delay(Interval));
            sender.SendNew();
        }

        // Returning ends the program, also when a problem does not react to a cancellation.
        if (!execution.IsCompleted)
            return new EndMessage(JobOutcome.Canceled, string.Create(CultureInfo.InvariantCulture, $"The run reached its limit of {job.MaximumSeconds} seconds."));
        await execution;
        sender.SendNew();
        return new EndMessage(JobOutcome.Completed);
    }
}

/// <summary>Sends what the results gained since the last time.</summary>
internal sealed class ResultSender(LiveResults results, Action<IReadOnlyList<WorkerMessage>> send)
{
    private readonly int[] sentRows = new int[results.Tables.Count];
    private ValueArray<ResultValue> sentValues;

    // Sends the messages together, so that a new best solution arrives with its row.
    public void SendNew()
    {
        var messages = new List<WorkerMessage>();
        for (var i = 0; i < sentRows.Length; i++)
        {
            var table = results.Tables[i];
            if (table.Count == sentRows[i])
                continue;
            var rows = table.RowsFrom(sentRows[i]);
            sentRows[i] += rows.Count;
            messages.Add(new RowsMessage(table.Name, rows));
        }

        var values = results.Values;
        messages.AddRange(values.Where(value => value.Value is not null && !sentValues.Contains(value)).Select(value => new ValueMessage(value)));
        sentValues = values;
        if (messages.Count > 0)
            send(messages);
    }
}
