using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace HEAL.HeuristicLib.Server;

/// <summary>Changes runs in the database.</summary>
/// <remarks>
/// Several replicas of the server, a client and the program of a run can act at the same time. Every change therefore names the
/// state that it expects, and has no effect when somebody else was faster.
/// </remarks>
public sealed class RunStore(
    IDbContextFactory<RunDatabase> databases, ImageStore images, ServerOptions options, DispatcherSignal signal, ServerMetrics metrics, TimeProvider clock)
{
    // Lists show the messages of many runs, and a program can send a long one.
    private const int LongestMessage = 4000;

    /// <summary>Stores runs and queues them.</summary>
    /// <param name="user">Who submits the runs.</param>
    /// <param name="requests">The checked requests, with the identifiers of images instead of their names.</param>
    /// <param name="batchName">The name of the batch, or null for a run without one.</param>
    /// <param name="cancellationToken">Ends the request.</param>
    public async Task<(StoredBatch? Batch, IReadOnlyList<StoredRun> Runs)> SubmitAsync(
        UserInfo user, IReadOnlyList<RunRequest> requests, string? batchName, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var batch = batchName is null
            ? null
            : new StoredBatch { Id = Guid.CreateVersion7(), Name = batchName, Owner = user.Name, Project = requests[0].Project!, Created = now };
        // Sorted, so that two requests with the same documents store them in the same order and never wait for each other.
        var documents = new SortedDictionary<string, string>(StringComparer.Ordinal);
        // Several identifiers of one millisecond have a random order. Sorted ones keep the order of the requests.
        var ids = requests.Select(_ => Guid.CreateVersion7()).Order().ToList();
        var runs = requests.Zip(ids, (request, id) => CreateRun(id, request, user, batch, now, documents)).ToList();

        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        foreach (var (hash, content) in documents)
            await StoreDocumentAsync(database, hash, content, now, cancellationToken);
        if (batch is not null)
            database.Batches.Add(batch);
        database.Runs.AddRange(runs);
        await database.SaveChangesAsync(cancellationToken);
        database.Changes.AddRange(runs.Select(run => new StoredChange { RunId = run.Id, Time = now, Status = RunStatus.Queued, Message = "Submitted." }));
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        signal.Wake();
        return (batch, runs);
    }

    /// <summary>Gives a program the job of its run.</summary>
    /// <param name="id">The run.</param>
    /// <param name="tokenHash">Shows that the program is the one that the server started last.</param>
    /// <param name="key">Tells a program that repeats its request from one that the platform started instead of it.</param>
    /// <param name="cancellationToken">Ends the request.</param>
    /// <returns>Null when nobody needs the program any more.</returns>
    public async Task<AttemptStart?> BeginAttemptAsync(Guid id, string tokenHash, string key, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        while (await database.Runs.AsNoTracking().SingleOrDefaultAsync(run => run.Id == id && run.TokenHash == tokenHash, cancellationToken) is StoredRun run
               && !IsFinal(run.Status))
        {
            if (run.Status == RunStatus.Running && run.AttemptKey == key)
                return await CreateStartAsync(database, run, cancellationToken);
            if (run.Attempt - run.ForgivenAttempts >= options.Limits.Attempts)
            {
                await FinishAsync(run, RunStatus.Failed, $"The run was interrupted {options.Limits.Attempts} times.", cancellationToken);
                return null;
            }
            if (await TryBeginAsync(database, run, key, cancellationToken))
                return await CreateStartAsync(database, run, cancellationToken);
            // The run changed in the meantime, so the next look decides.
        }
        return null;
    }

    /// <summary>Names the tables that the program of a run can fill.</summary>
    /// <returns>Null when the token does not belong to the run, or not any more.</returns>
    public async Task<ValueArray<string>?> FindTablesAsync(Guid id, string tokenHash, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var run = await database.Runs.Where(run => run.Id == id && run.TokenHash == tokenHash)
            .Select(run => new { run.ImageId, run.Problem }).SingleOrDefaultAsync(cancellationToken);
        if (run is null)
            return null;
        var problem = await images.FindProblemAsync(run.ImageId, run.Problem, cancellationToken);
        return [.. problem?.Tables.Select(table => table.Name) ?? []];
    }

    /// <summary>Stores messages of the program that works on a run.</summary>
    /// <param name="id">The run.</param>
    /// <param name="attempt">The attempt of the program.</param>
    /// <param name="tokenHash">Shows that the program is the one that the server started last.</param>
    /// <param name="tables">The result of <see cref="FindTablesAsync"/>.</param>
    /// <param name="batch">The messages.</param>
    /// <param name="cancellationToken">Ends the request.</param>
    /// <returns>False when the run ended or another program took it over, so this one can stop.</returns>
    /// <exception cref="InvalidDataException">The image did not describe one of the results.</exception>
    public async Task<bool> AppendAsync(
        Guid id, int attempt, string tokenHash, ValueArray<string> tables, MessageBatch batch, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var changed = await database.Runs
            .Where(run => run.Id == id && run.TokenHash == tokenHash && run.Attempt == attempt && run.Status == RunStatus.Running && run.Sequence == batch.Sequence - 1)
            .ExecuteUpdateAsync(set => set.SetProperty(run => run.Sequence, batch.Sequence), cancellationToken);
        if (changed == 0)
            // The program repeats a batch when it did not receive the answer to it.
            return await database.Runs.AnyAsync(run => run.Id == id && run.TokenHash == tokenHash && run.Attempt == attempt && run.Sequence >= batch.Sequence, cancellationToken);

        var now = clock.GetUtcNow().UtcDateTime;
        var stored = await database.Runs.SingleAsync(run => run.Id == id, cancellationToken);
        foreach (var message in batch.Messages)
        {
            switch (message)
            {
                case RowsMessage rows when tables.Contains(rows.Result):
                    await AddRowsAsync(database, stored, rows, cancellationToken);
                    break;
                case ValueMessage value:
                    await SetValueAsync(database, stored, value.Value, cancellationToken);
                    break;
                case EndMessage end:
                    if (end.Report is JsonElement report)
                    {
                        var content = report.GetRawText();
                        stored.ReportHash = HashOf(content);
                        await StoreDocumentAsync(database, stored.ReportHash, content, now, cancellationToken);
                    }
                    Finish(database, stored, Translate(end.Outcome), end.Message, now);
                    break;
                default:
                    throw new InvalidDataException("The image sent a result that it did not describe.");
            }
        }
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (IsFinal(stored.Status))
        {
            metrics.Finished(stored);
            signal.Wake();
        }
        return true;
    }

    /// <summary>Ends an unfinished run. Its results so far stay readable, and its program ends at its next message.</summary>
    /// <returns>False when the run has changed in the meantime.</returns>
    public async Task<bool> FinishAsync(StoredRun seen, RunStatus status, string? message, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        // Changing the row first locks it, so the program of the run cannot send its own end between the check and the change.
        var changed = await database.Runs
            .Where(run => run.Id == seen.Id && run.Attempt == seen.Attempt && run.Launches == seen.Launches && (run.Status == RunStatus.Queued || run.Status == RunStatus.Running))
            .ExecuteUpdateAsync(set => set.SetProperty(run => run.TokenHash, (string?)null), cancellationToken);
        if (changed == 0)
            return false;

        var stored = await database.Runs.SingleAsync(run => run.Id == seen.Id, cancellationToken);
        Finish(database, stored, status, message, clock.GetUtcNow().UtcDateTime);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        metrics.Finished(stored);
        signal.Wake();
        return true;
    }

    /// <summary>Queues a finished run again because a user wants to repeat it.</summary>
    public Task<bool> RestartAsync(StoredRun seen, string message, CancellationToken cancellationToken)
    {
        return RequeueAsync(seen, message, Forgive, cancellationToken);
    }

    /// <summary>Queues a run again whose program was lost.</summary>
    public Task<bool> RequeueLostAsync(StoredRun seen, string message, CancellationToken cancellationToken)
    {
        return RequeueAsync(seen, message, (set, now) => set.SetProperty(run => run.Queued, now), cancellationToken);
    }

    /// <summary>Queues a run again after the platform did not start its program.</summary>
    /// <param name="seen">The run as the caller knows it.</param>
    /// <param name="message">Why the run waits.</param>
    /// <param name="delay">How long the platform has time to recover before the server tries it again.</param>
    /// <param name="cancellationToken">Ends the request.</param>
    public Task<bool> RequeueUnstartedAsync(StoredRun seen, string message, TimeSpan delay, CancellationToken cancellationToken)
    {
        return RequeueAsync(seen, message, (set, now) => set
            .SetProperty(run => run.FailedLaunches, seen.FailedLaunches + 1)
            .SetProperty(run => run.NotBefore, now + delay), cancellationToken);
    }

    /// <summary>Lets a run wait again whose program the platform ended in favor of others and starts again by itself.</summary>
    /// <remarks>The attempt does not count, because the run did nothing wrong. Its launch and the token of its program stay valid.</remarks>
    public async Task InterruptAsync(StoredRun seen, string message, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var changed = await database.Runs
            .Where(run => run.Id == seen.Id && run.Attempt == seen.Attempt && run.Launches == seen.Launches && run.Status == RunStatus.Running)
            .ExecuteUpdateAsync(set => set
                .SetProperty(run => run.Status, RunStatus.Queued)
                .SetProperty(run => run.Message, message)
                .SetProperty(run => run.Quality, (string?)null)
                .SetProperty(run => run.Queued, now)
                .SetProperty(run => run.Started, (DateTime?)null)
                .SetProperty(run => run.ForgivenAttempts, run => run.ForgivenAttempts + 1), cancellationToken);
        if (changed == 0)
            return;

        await DeleteResultsAsync(database, [seen.Id], cancellationToken);
        database.Changes.Add(new StoredChange { RunId = seen.Id, Time = now, Attempt = seen.Attempt, Status = RunStatus.Queued, Message = message });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Cancels the unfinished runs of a batch.</summary>
    public async Task CancelBatchAsync(Guid batch, CancellationToken cancellationToken)
    {
        const string Message = "Canceled with its batch.";
        var now = clock.GetUtcNow().UtcDateTime;
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await database.Runs
            .Where(run => run.BatchId == batch && (run.Status == RunStatus.Queued || run.Status == RunStatus.Running))
            .ExecuteUpdateAsync(set => set
                .SetProperty(run => run.Status, RunStatus.Canceled)
                .SetProperty(run => run.Message, Message)
                .SetProperty(run => run.TokenHash, (string?)null)
                .SetProperty(run => run.Finished, now), cancellationToken);
        var canceled = await database.Runs.AsNoTracking().Where(run => run.BatchId == batch && run.Finished == now).ToListAsync(cancellationToken);
        database.Changes.AddRange(canceled.Select(run => new StoredChange { RunId = run.Id, Time = now, Attempt = run.Attempt, Status = run.Status, Message = Message }));
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        canceled.ForEach(metrics.Finished);
        signal.Wake();
    }

    /// <summary>Queues the failed and canceled runs of a batch again.</summary>
    public async Task RestartBatchAsync(Guid batch, CancellationToken cancellationToken)
    {
        const string Message = "Restarted with its batch.";
        var now = clock.GetUtcNow().UtcDateTime;
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await RequeueAsync(
            database.Runs.Where(run => run.BatchId == batch && (run.Status == RunStatus.Failed || run.Status == RunStatus.Canceled)),
            now, Message, Forgive, cancellationToken);
        var restarted = await database.Runs.AsNoTracking().Where(run => run.BatchId == batch && run.Queued == now)
            .Select(run => new { run.Id, run.Attempt }).ToListAsync(cancellationToken);
        await DeleteResultsAsync(database, [.. restarted.Select(run => run.Id)], cancellationToken);
        database.Changes.AddRange(restarted.Select(run => new StoredChange { RunId = run.Id, Time = now, Attempt = run.Attempt, Status = RunStatus.Queued, Message = Message }));
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        signal.Wake();
    }

    /// <summary>Forgets a run and its results. A program that works on it ends at its next message.</summary>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var deleted = await database.Runs.Where(run => run.Id == id).ExecuteDeleteAsync(cancellationToken);
        signal.Wake();
        return deleted > 0;
    }

    /// <summary>Forgets a batch with all its runs.</summary>
    public async Task DeleteBatchAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await database.Batches.Where(batch => batch.Id == id).ExecuteDeleteAsync(cancellationToken);
        signal.Wake();
    }

    /// <summary>Counts the unfinished runs of a user.</summary>
    public async Task<int> CountOpenAsync(string user, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await database.Runs.CountAsync(run => run.Owner == user && (run.Status == RunStatus.Queued || run.Status == RunStatus.Running), cancellationToken);
    }

    public static bool IsFinal(RunStatus status) => status is RunStatus.Completed or RunStatus.Canceled or RunStatus.Failed;

    // The wish of a user counts more than what happened before.
    private static void Forgive(UpdateSettersBuilder<StoredRun> set, DateTime now)
    {
        set.SetProperty(run => run.Queued, now)
            .SetProperty(run => run.ForgivenAttempts, run => run.Attempt)
            .SetProperty(run => run.FailedLaunches, 0)
            .SetProperty(run => run.NotBefore, (DateTime?)null);
    }

    private async Task<bool> RequeueAsync(
        StoredRun seen, string message, Action<UpdateSettersBuilder<StoredRun>, DateTime> change, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var changed = await RequeueAsync(
            database.Runs.Where(run => run.Id == seen.Id && run.Attempt == seen.Attempt && run.Launches == seen.Launches && run.Status == seen.Status),
            now, message, change, cancellationToken);
        if (changed == 0)
            return false;

        await DeleteResultsAsync(database, [seen.Id], cancellationToken);
        database.Changes.Add(new StoredChange { RunId = seen.Id, Time = now, Attempt = seen.Attempt, Status = RunStatus.Queued, Message = Shorten(message) });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        signal.Wake();
        return true;
    }

    // A run that waits again is like a new one, apart from its history and its counters.
    private static Task<int> RequeueAsync(
        IQueryable<StoredRun> runs, DateTime now, string message, Action<UpdateSettersBuilder<StoredRun>, DateTime> change, CancellationToken cancellationToken)
    {
        return runs.ExecuteUpdateAsync(set =>
        {
            set.SetProperty(run => run.Status, RunStatus.Queued)
                .SetProperty(run => run.Message, Shorten(message))
                .SetProperty(run => run.ReportHash, (string?)null)
                .SetProperty(run => run.Quality, (string?)null)
                .SetProperty(run => run.TokenHash, (string?)null)
                .SetProperty(run => run.Launched, (DateTime?)null)
                .SetProperty(run => run.Started, (DateTime?)null)
                .SetProperty(run => run.Finished, (DateTime?)null);
            change(set, now);
        }, cancellationToken);
    }

    private static async Task DeleteResultsAsync(RunDatabase database, List<Guid> ids, CancellationToken cancellationToken)
    {
        await database.Rows.Where(rows => ids.Contains(rows.RunId)).ExecuteDeleteAsync(cancellationToken);
        await database.Values.Where(value => ids.Contains(value.RunId)).ExecuteDeleteAsync(cancellationToken);
    }

    // Fails when the run has changed since it was read.
    private async Task<bool> TryBeginAsync(RunDatabase database, StoredRun run, string key, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var attempt = run.Attempt + 1;
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var changed = await database.Runs
            .Where(stored => stored.Id == run.Id && stored.TokenHash == run.TokenHash && stored.Attempt == run.Attempt && stored.Status == run.Status)
            .ExecuteUpdateAsync(set => set
                .SetProperty(stored => stored.Status, RunStatus.Running)
                .SetProperty(stored => stored.Attempt, attempt)
                .SetProperty(stored => stored.AttemptKey, key)
                .SetProperty(stored => stored.Sequence, 0)
                .SetProperty(stored => stored.FailedLaunches, 0)
                .SetProperty(stored => stored.Started, now)
                .SetProperty(stored => stored.Message, (string?)null)
                .SetProperty(stored => stored.Quality, (string?)null), cancellationToken);
        if (changed == 0)
            return false;

        // The platform can replace a program by itself. The new one starts from the beginning, so the results would mix.
        await DeleteResultsAsync(database, [run.Id], cancellationToken);
        database.Changes.Add(new StoredChange { RunId = run.Id, Time = now, Attempt = attempt, Status = RunStatus.Running, Message = "A program started." });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        metrics.Started(run, now);
        run.Attempt = attempt;
        return true;
    }

    private static async Task<AttemptStart> CreateStartAsync(RunDatabase database, StoredRun run, CancellationToken cancellationToken)
    {
        var documents = await database.Documents.Where(document => document.Hash == run.ConfigurationHash || document.Hash == run.DataHash)
            .ToDictionaryAsync(document => document.Hash, document => document.Content, cancellationToken);
        JsonElement? data = run.DataHash is null ? null : JsonElement.Parse(documents[run.DataHash]);
        return new AttemptStart(run.Attempt, new Job(run.Problem, ConfigurationJson.Read(documents[run.ConfigurationHash]), run.Seed, data, run.MaximumSeconds));
    }

    private static StoredRun CreateRun(
        Guid id, RunRequest request, UserInfo user, StoredBatch? batch, DateTime now, SortedDictionary<string, string> documents)
    {
        return new StoredRun
        {
            Id = id,
            BatchId = batch?.Id,
            Owner = user.Name,
            Project = request.Project!,
            ImageId = request.Image,
            Problem = request.Problem,
            ConfigurationHash = Keep(request.Configuration),
            DataHash = request.Data is JsonElement data ? Keep(data) : null,
            Seed = request.Seed ?? System.Random.Shared.Next(),
            Labels = request.Labels is ValueMap<string, string> { IsEmpty: false } labels ? JsonSerializer.Serialize(labels, ServerJson.Options) : null,
            Priority = request.Priority,
            Cores = request.Resources!.Cores!.Value,
            MemoryMegabytes = request.Resources.MemoryMegabytes!.Value,
            MaximumSeconds = request.Resources.MaximumSeconds!.Value,
            Status = RunStatus.Queued,
            Created = now,
            Queued = now
        };

        string Keep(JsonElement document)
        {
            var content = document.GetRawText();
            var hash = HashOf(content);
            documents[hash] = content;
            return hash;
        }
    }

    private static string HashOf(string content) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    // The new time keeps the cleanup from deleting a document that a run is about to use.
    private static async Task StoreDocumentAsync(RunDatabase database, string hash, string content, DateTime now, CancellationToken cancellationToken)
    {
        await database.Database.ExecuteSqlAsync(
            $"INSERT INTO documents (hash, content, last_used) VALUES ({hash}, {content}, {now}) ON CONFLICT (hash) DO UPDATE SET last_used = excluded.last_used",
            cancellationToken);
    }

    private static async Task AddRowsAsync(RunDatabase database, StoredRun run, RowsMessage message, CancellationToken cancellationToken)
    {
        var last = await database.Rows
            .Where(rows => rows.RunId == run.Id && rows.Attempt == run.Attempt && rows.Table == message.Result)
            .OrderByDescending(rows => rows.Id)
            .Select(rows => new { rows.FirstRow, rows.Count })
            .FirstOrDefaultAsync(cancellationToken);
        database.Rows.Add(new StoredRows
        {
            RunId = run.Id,
            Attempt = run.Attempt,
            Table = message.Result,
            FirstRow = last is null ? 0 : last.FirstRow + last.Count,
            Count = message.Rows.Count,
            Rows = JsonSerializer.Serialize(message.Rows, ServerJson.Options)
        });
    }

    private static async Task SetValueAsync(RunDatabase database, StoredRun run, ResultValue value, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize<Result>(value, ServerJson.Options);
        if (await database.Values.FindAsync([run.Id, value.Name], cancellationToken) is StoredValue stored)
            stored.Value = json;
        else
            database.Values.Add(new StoredValue { RunId = run.Id, Name = value.Name, Value = json });
        if (value.Name == ResultValue.BestSolution)
            run.Quality = value.Quality is ValueArray<double> quality ? JsonSerializer.Serialize(quality, ServerJson.Options) : null;
    }

    private static void Finish(RunDatabase database, StoredRun run, RunStatus status, string? message, DateTime now)
    {
        run.Status = status;
        run.Message = message is null ? null : Shorten(message);
        run.Finished = now;
        database.Changes.Add(new StoredChange { RunId = run.Id, Time = now, Attempt = run.Attempt, Status = status, Message = run.Message });
    }

    private static string Shorten(string message) => message.Length > LongestMessage ? message[..LongestMessage] : message;

    private static RunStatus Translate(JobOutcome outcome)
    {
        return outcome switch
        {
            JobOutcome.Completed => RunStatus.Completed,
            JobOutcome.Canceled => RunStatus.Canceled,
            JobOutcome.Rejected or JobOutcome.Failed => RunStatus.Failed,
            _ => throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"Unknown outcome {(int)outcome}."))
        };
    }
}
