using System.Text.Json;
using HEAL.HeuristicLib.Worker;
using Microsoft.EntityFrameworkCore;

namespace HEAL.HeuristicLib.Server;

/// <summary>Which runs a client asks for.</summary>
/// <param name="Batch">Only the runs of this batch.</param>
/// <param name="Status">Only the runs with this status.</param>
/// <param name="Project">Only the runs of this project.</param>
/// <param name="Before">Only runs that are older than this one, to continue a list.</param>
/// <param name="Limit">The most runs to return, up to <see cref="LargestLimit"/>.</param>
public sealed record RunFilter(Guid? Batch = null, RunStatus? Status = null, string? Project = null, Guid? Before = null, int Limit = RunFilter.DefaultLimit)
{
    public const int DefaultLimit = 100;
    public const int LargestLimit = 1000;
}

/// <summary>Reads runs and their results from the database in the form for clients.</summary>
public sealed class RunReader(IDbContextFactory<RunDatabase> databases, ImageStore images)
{
    /// <summary>Lists runs from the newest to the oldest, without their configurations and data.</summary>
    public async Task<IReadOnlyList<RunInfo>> ListAsync(RunFilter filter, UserInfo user, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var runs = VisibleTo(database.Runs.AsNoTracking(), user);
        if (filter.Batch is Guid batch)
            runs = runs.Where(run => run.BatchId == batch);
        if (filter.Status is RunStatus status)
            runs = runs.Where(run => run.Status == status);
        if (filter.Project is string project)
            runs = runs.Where(run => run.Project == project);
        if (filter.Before is Guid before)
            runs = runs.Where(run => run.Id < before);
        var found = await runs.OrderByDescending(run => run.Id).Take(filter.Limit).ToListAsync(cancellationToken);
        return [.. found.Select(run => ToInfo(run))];
    }

    /// <summary>Finds a run that a user can see.</summary>
    public async Task<StoredRun?> FindAsync(Guid id, UserInfo user, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await VisibleTo(database.Runs.AsNoTracking(), user).SingleOrDefaultAsync(run => run.Id == id, cancellationToken);
    }

    /// <summary>Adds the documents of a run to what the list shows.</summary>
    public async Task<RunInfo> DescribeAsync(StoredRun run, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var documents = await database.Documents
            .Where(document => document.Hash == run.ConfigurationHash || document.Hash == run.DataHash || document.Hash == run.ReportHash)
            .ToDictionaryAsync(document => document.Hash, document => document.Content, cancellationToken);
        return ToInfo(run) with { Configuration = Read(run.ConfigurationHash), Data = Read(run.DataHash), Report = Read(run.ReportHash) };

        JsonElement? Read(string? hash) => hash is null ? null : Parse(documents.GetValueOrDefault(hash));
    }

    public async Task<IReadOnlyList<RunChange>> ReadChangesAsync(Guid run, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await database.Changes.AsNoTracking().Where(change => change.RunId == run).OrderBy(change => change.Id)
            .Select(change => new RunChange(change.Time, change.Attempt, change.Status, change.Message)).ToListAsync(cancellationToken);
    }

    /// <summary>Reads all results that a run has so far, also the empty ones.</summary>
    public async Task<ValueArray<Result>> ReadResultsAsync(StoredRun run, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var problem = await images.FindProblemAsync(run.ImageId, run.Problem, cancellationToken);
        var rows = await database.Rows.AsNoTracking()
            .Where(stored => stored.RunId == run.Id && stored.Attempt == run.Attempt)
            .OrderBy(stored => stored.Id)
            .ToListAsync(cancellationToken);
        var values = await database.Values.AsNoTracking().Where(value => value.RunId == run.Id).ToListAsync(cancellationToken);

        var tables = (problem?.Tables ?? []).Select(table => new ResultTable(table.Name, table.Columns,
            [.. rows.Where(stored => stored.Table == table.Name).SelectMany(stored => ReadRows(stored.Rows))]));
        var found = values.Select(value => JsonSerializer.Deserialize<Result>(value.Value, ServerJson.Options)!).ToList();
        if (!found.Exists(value => value.Name == ResultValue.BestSolution))
            found.Add(new ResultValue(ResultValue.BestSolution, problem?.Candidate ?? "", null, null));
        return [.. tables, .. found];
    }

    public async Task<IReadOnlyList<BatchInfo>> ListBatchesAsync(UserInfo user, Guid? id, Guid? before, int limit, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var projects = user.Projects.ToArray();
        var batches = await database.Batches.AsNoTracking()
            .Where(batch => user.IsAdministrator || projects.Contains(batch.Project) || batch.Owner == user.Name)
            .Where(batch => (id == null || batch.Id == id) && (before == null || batch.Id < before))
            .OrderByDescending(batch => batch.Id).Take(limit).ToListAsync(cancellationToken);
        var ids = batches.Select(batch => batch.Id).ToList();
        var counts = (await database.Runs.Where(run => run.BatchId != null && ids.Contains(run.BatchId.Value))
                .GroupBy(run => new { run.BatchId, run.Status })
                .Select(group => new { group.Key.BatchId, group.Key.Status, Count = group.Count() })
                .ToListAsync(cancellationToken))
            .ToDictionary(count => (count.BatchId, count.Status), count => count.Count);
        return [.. batches.Select(batch => new BatchInfo(batch.Id, batch.Name, batch.Owner, batch.Project, batch.Created, new RunCounts(
            Count(batch, RunStatus.Queued), Count(batch, RunStatus.Running), Count(batch, RunStatus.Completed),
            Count(batch, RunStatus.Canceled), Count(batch, RunStatus.Failed))))];

        int Count(StoredBatch batch, RunStatus status) => counts.GetValueOrDefault((batch.Id, status));
    }

    public static ValueArray<ValueArray<object>> ReadRows(string rows) => JsonSerializer.Deserialize<ValueArray<ValueArray<object>>>(rows, ServerJson.Options);

    public static RunInfo ToInfo(StoredRun run)
    {
        return new RunInfo(
            run.Id, run.Status, run.Message, run.Problem, run.Seed, run.ImageId, run.Owner, run.Project, run.Priority,
            new RunResources(run.Cores, run.MemoryMegabytes, run.MaximumSeconds),
            run.Attempt, run.Created, run.Queued, run.Started, run.Finished, Parse(run.Quality), run.BatchId, Parse(run.Labels));
    }

    private static IQueryable<StoredRun> VisibleTo(IQueryable<StoredRun> runs, UserInfo user)
    {
        var projects = user.Projects.ToArray();
        return user.IsAdministrator ? runs : runs.Where(run => run.Owner == user.Name || projects.Contains(run.Project));
    }

    private static JsonElement? Parse(string? json) => json is null ? null : JsonElement.Parse(json);
}
