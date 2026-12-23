using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;

namespace HEAL.HeuristicLib.Server;

/// <summary>Carries out the requests of clients within their rights.</summary>
public sealed class Requests(RunStore runs, RunReader reader, RunRules rules, ImageStore images, ServerOptions options)
{
    private const int LongestBatchName = 200;

    // The table of a batch has a column for each of them.
    private const int MostLabelNames = 100;

    public async Task<(BatchInfo? Batch, IReadOnlyList<RunInfo> Runs, ProblemHttpResult? Problem)> SubmitAsync(
        IReadOnlyList<RunRequest> requests, string? batchName, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (batchName is not null && (string.IsNullOrWhiteSpace(batchName) || batchName.Length > LongestBatchName))
            return (null, [], ServerApi.Rejected($"A batch needs a name of at most {LongestBatchName} characters."));

        var user = GetUser(principal);
        var approved = await images.ListAsync(cancellationToken);
        var complete = new List<RunRequest>();
        foreach (var request in requests)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (accepted, problem) = rules.Complete(request, user, approved);
            if (accepted is null)
                return (null, [], ServerApi.Rejected(requests.Count == 1 ? problem! : $"Run {complete.Count + 1}: {problem}"));
            complete.Add(accepted);
        }
        if (batchName is not null && complete.DistinctBy(request => request.Project).Skip(1).Any())
            return (null, [], ServerApi.Rejected("The runs of a batch belong to one project."));
        if (complete.SelectMany(request => request.Labels?.Select(label => label.Key) ?? []).Distinct().Count() > MostLabelNames)
            return (null, [], ServerApi.Rejected($"The runs of a batch can have at most {MostLabelNames} different labels."));
        if (await CheckOpenAsync(user.Name, complete.Count, cancellationToken) is ProblemHttpResult excess)
            return (null, [], excess);

        var (batch, stored) = await runs.SubmitAsync(user, complete, batchName, cancellationToken);
        var info = batch is null ? null : new BatchInfo(batch.Id, batch.Name, batch.Owner, batch.Project, batch.Created, new RunCounts(stored.Count, 0, 0, 0, 0));
        return (info, [.. stored.Select(RunReader.ToInfo)], null);
    }

    public Task<IReadOnlyList<RunInfo>> ListAsync(RunFilter filter, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        return reader.ListAsync(filter, GetUser(principal), cancellationToken);
    }

    public Task<StoredRun?> FindAsync(Guid id, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        return reader.FindAsync(id, GetUser(principal), cancellationToken);
    }

    /// <summary>Whether a user can cancel, restart and delete the runs of an owner. The members of a project can only read them.</summary>
    public bool CanChange(string owner, ClaimsPrincipal principal)
    {
        var user = GetUser(principal);
        return user.IsAdministrator || user.Name == owner;
    }

    public Task<Results<Accepted<RunInfo>, NotFound, ForbidHttpResult, ProblemHttpResult>> CancelAsync(Guid id, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        return ChangeAsync(id, principal, additional: 0, run => RunStore.IsFinal(run.Status)
            ? Task.FromResult(false)
            : runs.FinishAsync(run, RunStatus.Canceled, null, cancellationToken), "The run has finished.", cancellationToken);
    }

    public Task<Results<Accepted<RunInfo>, NotFound, ForbidHttpResult, ProblemHttpResult>> RestartAsync(Guid id, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        return ChangeAsync(id, principal, additional: 1, run => RunStore.IsFinal(run.Status)
            ? runs.RestartAsync(run, "Restarted.", cancellationToken)
            : Task.FromResult(false), "The run has not finished.", cancellationToken);
    }

    public Task<IReadOnlyList<BatchInfo>> ListBatchesAsync(Guid? before, int limit, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        return reader.ListBatchesAsync(GetUser(principal), null, before, limit, cancellationToken);
    }

    public async Task<BatchInfo?> FindBatchAsync(Guid id, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        return (await reader.ListBatchesAsync(GetUser(principal), id, null, 1, cancellationToken)).FirstOrDefault();
    }

    public async Task<Results<NoContent, NotFound, ForbidHttpResult, ProblemHttpResult>> RestartBatchAsync(Guid id, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (await FindBatchAsync(id, principal, cancellationToken) is not BatchInfo batch)
            return TypedResults.NotFound();
        if (!CanChange(batch.Owner, principal))
            return TypedResults.Forbid();
        if (await CheckOpenAsync(batch.Owner, batch.Runs.Failed + batch.Runs.Canceled, cancellationToken) is ProblemHttpResult excess)
            return excess;
        await runs.RestartBatchAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    public async Task<Results<NoContent, NotFound, ForbidHttpResult>> ChangeBatchAsync(
        Guid id, ClaimsPrincipal principal, Func<Task> change, CancellationToken cancellationToken)
    {
        if (await FindBatchAsync(id, principal, cancellationToken) is not BatchInfo batch)
            return TypedResults.NotFound();
        if (!CanChange(batch.Owner, principal))
            return TypedResults.Forbid();
        await change();
        return TypedResults.NoContent();
    }

    /// <summary>Writes the runs of a batch as a table, with a column for each label, for tools such as pandas or Excel.</summary>
    public async Task<string> ExportAsync(Guid batch, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var all = new List<RunInfo>();
        IReadOnlyList<RunInfo> page;
        do
        {
            page = await ListAsync(new RunFilter(batch, Before: all.LastOrDefault()?.Id, Limit: RunFilter.LargestLimit), principal, cancellationToken);
            all.AddRange(page);
        } while (page.Count == RunFilter.LargestLimit);
        all.Reverse();

        var labels = all.Select(run => run.Labels is JsonElement element
            ? element.EnumerateObject().ToDictionary(label => label.Name, label => label.Value.GetString() ?? "")
            : []).ToList();
        var names = labels.SelectMany(label => label.Keys).Distinct().Order(StringComparer.Ordinal).ToList();
        var objectives = all.Select(run => run.Quality?.GetArrayLength() ?? 0).DefaultIfEmpty().Max();
        List<string> columns = ["run", "problem", "status", "seed", "attempt", "seconds",
            .. Enumerable.Range(1, objectives).Select(number => objectives == 1 ? "quality" : $"quality{number}")];
        var text = new StringBuilder();
        AppendLine(text, [.. columns, .. names.Select(name => columns.Contains(name) ? $"label.{name}" : name)]);
        foreach (var (run, values) in all.Zip(labels))
        {
            var seconds = run.Finished - run.Started;
            AppendLine(text,
            [
                run.Id.ToString(), run.Problem, run.Status.ToString().ToLowerInvariant(),
                run.Seed.ToString(CultureInfo.InvariantCulture), run.Attempt.ToString(CultureInfo.InvariantCulture),
                seconds?.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture) ?? "",
                .. Enumerable.Range(0, objectives).Select(index => run.Quality is JsonElement quality ? ReadNumber(quality[index]) : ""),
                .. names.Select(name => values.GetValueOrDefault(name, ""))
            ]);
        }
        return text.ToString();
    }

    private static void AppendLine(StringBuilder text, IEnumerable<string> fields)
    {
        text.AppendJoin(',', fields.Select(field => Quote(Defuse(field)))).Append("\r\n");
    }

    // Excel executes a text that starts like a formula, and labels can come from somebody else.
    private static string Defuse(string field)
    {
        return field.Length > 0 && "=+-@\t\r".Contains(field[0]) && !double.TryParse(field, NumberStyles.Float, CultureInfo.InvariantCulture, out _)
            ? $"'{field}"
            : field;
    }

    private static string Quote(string field) => field.IndexOfAny([',', '"', '\r', '\n']) < 0 ? field : $"\"{field.Replace("\"", "\"\"")}\"";

    // An infinite quality is an object, because JSON has no number for it.
    private static string ReadNumber(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.Object ? value.GetProperty("$real").GetString()! : value.GetRawText();
    }

    private async Task<Results<Accepted<RunInfo>, NotFound, ForbidHttpResult, ProblemHttpResult>> ChangeAsync(
        Guid id, ClaimsPrincipal principal, int additional, Func<StoredRun, Task<bool>> change, string conflict, CancellationToken cancellationToken)
    {
        // The program of the run can change it at the same moment, so a second look decides.
        for (var look = 0; look < 2; look++)
        {
            if (await FindAsync(id, principal, cancellationToken) is not StoredRun run)
                return TypedResults.NotFound();
            if (!CanChange(run.Owner, principal))
                return TypedResults.Forbid();
            if (additional > 0 && await CheckOpenAsync(run.Owner, additional, cancellationToken) is ProblemHttpResult excess)
                return excess;
            if (await change(run))
                return TypedResults.Accepted($"/runs/{id}", RunReader.ToInfo((await FindAsync(id, principal, cancellationToken))!));
        }
        return TypedResults.Problem(conflict, statusCode: StatusCodes.Status409Conflict);
    }

    private async Task<ProblemHttpResult?> CheckOpenAsync(string owner, int additional, CancellationToken cancellationToken)
    {
        return await runs.CountOpenAsync(owner, cancellationToken) + additional > options.Limits.OpenRuns
            ? TypedResults.Problem($"A user can have at most {options.Limits.OpenRuns} unfinished runs.", statusCode: StatusCodes.Status429TooManyRequests)
            : null;
    }

    private UserInfo GetUser(ClaimsPrincipal principal) => AccessSetup.GetUser(principal, options.Access);
}
