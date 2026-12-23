using Microsoft.EntityFrameworkCore;

namespace HEAL.HeuristicLib.Server;

/// <summary>Deletes what the server does not need any more.</summary>
public sealed partial class Cleanup(IDbContextFactory<RunDatabase> databases, ServerOptions options, TimeProvider clock, ILogger<Cleanup> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    // A request can be about to use a document that no stored run uses.
    private static readonly TimeSpan UnusedTime = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await CleanAsync(clock.GetUtcNow().UtcDateTime, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailed(exception);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task CleanAsync(DateTime now, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        if (options.Limits.KeepDays is int days)
        {
            var oldest = now.AddDays(-days);
            await database.Runs.Where(run => run.Finished < oldest).ExecuteDeleteAsync(cancellationToken);
            await database.Batches.Where(batch => batch.Created < oldest && !database.Runs.Any(run => run.BatchId == batch.Id)).ExecuteDeleteAsync(cancellationToken);
        }

        var oldestUse = now - UnusedTime;
        var unused = database.Documents.Where(document => document.LastUsed < oldestUse
            && !database.Runs.Any(run => run.ConfigurationHash == document.Hash)
            && !database.Runs.Any(run => run.DataHash == document.Hash)
            && !database.Runs.Any(run => run.ReportHash == document.Hash));
        // Each in a change of its own. A request that stores several documents and one large change could wait for each other.
        foreach (var hash in await unused.Select(document => document.Hash).ToListAsync(cancellationToken))
            await unused.Where(document => document.Hash == hash).ExecuteDeleteAsync(cancellationToken);
    }

    [LoggerMessage(LogLevel.Error, "The cleanup of the database failed.")]
    private partial void LogFailed(Exception exception);
}
