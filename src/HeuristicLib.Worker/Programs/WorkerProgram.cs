using System.Reflection;
using System.Text.Json;
using System.Text.Json.Schema;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Worker;

/// <summary>Turns a program with its own problems and operators into one that a server can describe and run.</summary>
/// <remarks>
/// The program has two commands. <c>describe</c> writes a <see cref="WorkerDescription"/>. <c>run</c> reads a <see cref="Job"/>
/// from the standard input and writes one <see cref="WorkerMessage"/> per line. A program that a server started exchanges the
/// same data with the server instead, as <see cref="ServerProtocol"/> describes.
/// </remarks>
public sealed class WorkerProgram
{
    private readonly ConfigurationCatalog catalog;
    private readonly List<IOffer> offers = [];

    /// <param name="assemblies">The assemblies with the program's own components. Those of HeuristicLib are always included.</param>
    public WorkerProgram(params Assembly[] assemblies)
    {
        catalog = ConfigurationCatalog.Discover([typeof(GeneticAlgorithm<>).Assembly, .. assemblies]);
        catalog.Validate().ThrowIfInvalid();
    }

    /// <summary>Offers a problem that brings its own data.</summary>
    /// <exception cref="ArgumentException">The problem has several objectives, or another one has the same name.</exception>
    public WorkerProgram Offer<TProblem, TCandidate, TSearchSpace>(string name, Problem<TProblem, TCandidate, TSearchSpace> problem)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return Add(new Offer<TProblem, TCandidate, TSearchSpace>(name, problem, data: null, supplied => supplied is null
            ? problem
            : throw new ArgumentException($"The problem '{name}' takes no data.")));
    }

    /// <summary>Offers a problem whose data comes with each job.</summary>
    /// <param name="name">Identifies the problem.</param>
    /// <param name="create">Creates the problem from the data. Its objective must not depend on the data.</param>
    /// <param name="example">Data that shows a client what to send.</param>
    /// <exception cref="ArgumentException">The problem has several objectives, or another one has the same name.</exception>
    public WorkerProgram Offer<TData, TProblem, TCandidate, TSearchSpace>(
        string name, Func<TData, Problem<TProblem, TCandidate, TSearchSpace>> create, TData example)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var data = new DataDescription(
            JsonSerializer.SerializeToElement(WorkerJson.Options.GetJsonSchemaAsNode(typeof(TData), new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true })),
            JsonSerializer.SerializeToElement(example, WorkerJson.Options));
        return Add(new Offer<TProblem, TCandidate, TSearchSpace>(name, create(example), data, supplied => supplied is JsonElement element
            ? create(element.Deserialize<TData>(WorkerJson.Options) ?? throw new ArgumentException("The data is null."))
            : throw new ArgumentException($"The problem '{name}' requires data.")));
    }

    /// <summary>Executes the command that the arguments name.</summary>
    /// <returns>The exit code of the program: 0 for success, 1 for a run that did not complete and 2 for an unknown command.</returns>
    public async Task<int> RunAsync(string[] args)
    {
        // Only messages may reach the standard output, whatever a problem or an operator prints.
        await using var output = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
        Console.SetOut(Console.Error);

        using var server = ServerConnection.FromEnvironment();
        switch (args)
        {
            case ["describe"] when server is not null:
                await server.DescribeAsync(Describe());
                return 0;
            case ["describe"]:
                await output.WriteLineAsync(JsonSerializer.Serialize(Describe(), WorkerJson.Options));
                return 0;
            case ["run"] when server is not null:
                return await RunForServerAsync(server);
            case ["run"]:
                var end = await RunJobAsync(ReadJobAsync, messages =>
                {
                    foreach (var message in messages)
                        output.WriteLine(JsonSerializer.Serialize(message, WorkerJson.Options));
                });
                await output.WriteLineAsync(JsonSerializer.Serialize<WorkerMessage>(end, WorkerJson.Options));
                return end.Outcome == JobOutcome.Completed ? 0 : 1;
            default:
                await Console.Error.WriteLineAsync("Use 'describe', or 'run' with a job on the standard input.");
                return 2;
        }
    }

    // Succeeds when the server has the outcome, also that of a run that failed. Starting the program again would not help.
    private async Task<int> RunForServerAsync(ServerConnection server)
    {
        if (await server.BeginAsync() is not Job job)
            return 0;

        var execution = RunJobAsync(() => Task.FromResult(job), server.Send);
        // Returning ends the program, also when a problem does not react to a cancellation.
        if (await Task.WhenAny(execution, server.Sending) == server.Sending && !await server.Sending)
            return 0;
        server.Send([await execution]);
        await server.FinishAsync();
        return 0;
    }

    private WorkerProgram Add(IOffer offer)
    {
        if (offers.Exists(other => other.Name == offer.Name))
            throw new ArgumentException($"The program already offers a problem '{offer.Name}'.");
        offers.Add(offer);
        return this;
    }

    private WorkerDescription Describe()
    {
        var components = catalog.Types.Keys.Order(StringComparer.Ordinal).Select(id => JsonElement.Parse(catalog.Describe(id).ToJson()));
        return new WorkerDescription(WorkerDescription.CurrentVersion, [.. offers.Select(offer => offer.Describe(catalog))], [.. components]);
    }

    private static async Task<Job> ReadJobAsync()
    {
        await using var input = Console.OpenStandardInput();
        return await JsonSerializer.DeserializeAsync<Job>(input, WorkerJson.Options) ?? throw new JsonException("The job is null.");
    }

    private async Task<EndMessage> RunJobAsync(Func<Task<Job>> readJob, Action<IReadOnlyList<WorkerMessage>> send)
    {
        try
        {
            var job = await readJob();
            var offer = offers.Find(candidate => candidate.Name == job.Problem) ?? throw new ArgumentException($"Unknown problem '{job.Problem}'.");
            return await offer.RunAsync(catalog, job, send);
        }
        catch (Exception exception)
        {
            await Console.Error.WriteLineAsync(exception.ToString());
            return new EndMessage(JobOutcome.Failed, exception.Message);
        }
    }
}
