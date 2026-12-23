using System.Data.Common;
using System.Globalization;
using HEAL.HeuristicLib.Worker;
using Microsoft.EntityFrameworkCore;

namespace HEAL.HeuristicLib.Server;

/// <summary>Makes the platform run what the database says should run.</summary>
/// <remarks>
/// Each check compares the unfinished runs with the programs that exist, and corrects the difference. The dispatcher remembers nothing
/// about them between two checks. It therefore continues correctly after a restart, and several replicas can check at the same time: a
/// change in the database has an effect for one of them only, and starting or removing a program twice does no harm.
/// </remarks>
public sealed partial class Dispatcher(
    IDbContextFactory<RunDatabase> databases,
    RunStore runs,
    ILauncher launcher,
    DispatcherSignal signal,
    ServerMetrics metrics,
    ServerIdentity identity,
    ServerOptions options,
    TimeProvider clock,
    ILogger<Dispatcher> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    // How long a program that the server has just started can be missing from the list of the platform.
    private static readonly TimeSpan StartTime = TimeSpan.FromSeconds(30);

    // A program ends itself at the time limit of its run. Only one that does not react needs help.
    private static readonly TimeSpan OverTime = TimeSpan.FromSeconds(60);

    // A program that started after the platform was asked is still a waiting one in the answer. The clocks of replicas differ a little.
    private static readonly TimeSpan ClockDifference = TimeSpan.FromSeconds(10);

    // How often the platform can refuse a run or lose it before its program starts.
    private const int FailedLaunches = 5;

    // The platform gets more time after each of them: 5, 20, 80 and 320 seconds.
    private static readonly TimeSpan FirstRetry = TimeSpan.FromSeconds(5);
    private const double RetryFactor = 4;

    private const int ParallelLaunches = 8;
    private const int CheckMemoryMegabytes = 512;
    private const double CheckSeconds = 120;

    // When the last check ended, and since when there was no long break between two of them.
    private DateTime lastCheck;
    private DateTime watchedSince;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckAsync(stoppingToken);
                await signal.WaitAsync(Interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // The platform or the database is unreachable. The programs continue without the server.
                LogCheckFailed(exception);
                await Task.Delay(Interval, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    /// <summary>Compares once and corrects the differences.</summary>
    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        // Listed before the runs are read: a program sends its outcome before it ends, so an ended program whose run is still open has none.
        var listed = clock.GetUtcNow().UtcDateTime;
        if (lastCheck + StartTime < listed)
            watchedSince = listed;
        var programs = (await launcher.ListAsync(cancellationToken)).ToDictionary(program => program.Name);
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var launchedImages = await database.Images.AsNoTracking().Where(image => image.Status == ImageStatus.Checking).ToListAsync(cancellationToken);
        var launchedRuns = await ReadLaunchedAsync(database, cancellationToken);

        foreach (var image in launchedImages)
            await TryAsync(NameOf(image), () => CheckImageAsync(database, image, programs, listed, cancellationToken), cancellationToken);
        foreach (var run in launchedRuns)
            await TryAsync(NameOf(run), () => CheckRunAsync(database, run, programs, listed, cancellationToken), cancellationToken);
        await LaunchNextAsync(database, launchedRuns, cancellationToken);
        await metrics.CountOpenAsync(database, cancellationToken);

        var needed = launchedRuns.Select(NameOf).Concat(launchedImages.Select(NameOf)).ToHashSet();
        await Parallel.ForEachAsync(programs.Keys.Where(name => !needed.Contains(name)), InParallel(cancellationToken), async (name, token) =>
            await TryAsync(name, async () =>
            {
                // Launched by another replica after this one had read the runs.
                if (!await IsNeededAsync(name, token))
                    await launcher.RemoveAsync(name, token);
            }, cancellationToken));
        lastCheck = clock.GetUtcNow().UtcDateTime;
    }

    private static string NameOf(StoredRun run) => NameOf(run.Id, run.Launches);

    private static string NameOf(Guid run, int launch) => string.Create(CultureInfo.InvariantCulture, $"hl-{run:N}-{launch}");

    // Several servers on one platform can ask the same image.
    private string NameOf(StoredImage image)
    {
        const int Length = 12;
        return string.Create(CultureInfo.InvariantCulture, $"hl-image-{identity.Name}-{image.Id[(image.Id.IndexOf(':') + 1)..][..Length]}-{image.Launches}");
    }

    private static ParallelOptions InParallel(CancellationToken cancellationToken)
    {
        return new ParallelOptions { MaxDegreeOfParallelism = ParallelLaunches, CancellationToken = cancellationToken };
    }

    // What goes wrong with one program must not keep the server from looking after the others. Without the database it can do nothing.
    private async Task TryAsync(string program, Func<Task> action, CancellationToken cancellationToken)
    {
        try
        {
            await action();
        }
        // A platform that does not answer in time looks like a cancellation.
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested && !IsDatabaseLost(exception))
        {
            LogProgramFailed(exception, program);
        }
    }

    // Entity Framework wraps the error of a query.
    private static bool IsDatabaseLost(Exception exception) => (exception as DbException ?? exception.InnerException as DbException)?.IsTransient ?? false;

    // A program can finish while the server is away, and needs a moment to say so when the server returns.
    private bool IsOver(DateTime started, double maximumSeconds)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return started.AddSeconds(maximumSeconds) + OverTime < now && watchedSince + OverTime < now;
    }

    private static Task<List<StoredRun>> ReadLaunchedAsync(RunDatabase database, CancellationToken cancellationToken)
    {
        return database.Runs.AsNoTracking()
            .Where(run => run.Launched != null && (run.Status == RunStatus.Queued || run.Status == RunStatus.Running))
            .ToListAsync(cancellationToken);
    }

    private async Task CheckRunAsync(
        RunDatabase database, StoredRun run, Dictionary<string, LaunchedProgram> programs, DateTime listed, CancellationToken cancellationToken)
    {
        if (!programs.TryGetValue(NameOf(run), out var program))
        {
            // Compared with the time of the list, because the program can be younger than the list.
            if (run.Launched + StartTime < listed)
                await StartAgainAsync(run, "The program disappeared.", cancellationToken);
            return;
        }

        switch (program.State)
        {
            case ProgramState.Ended:
                await runs.FinishAsync(run, RunStatus.Failed, program.Message, cancellationToken);
                break;
            case ProgramState.Lost:
                await StartAgainAsync(run, program.Message, cancellationToken);
                break;
            case var _ when run.Started is DateTime started && IsOver(started, run.MaximumSeconds):
                await runs.FinishAsync(run, RunStatus.Canceled,
                    string.Create(CultureInfo.InvariantCulture, $"The run reached its limit of {run.MaximumSeconds} seconds."), cancellationToken);
                break;
            case ProgramState.Waiting when run.Status == RunStatus.Running && run.Started + ClockDifference < listed:
                await runs.InterruptAsync(run, "The platform took the place of the run away and starts it again later.", cancellationToken);
                break;
            case ProgramState.Waiting when run.Status == RunStatus.Queued && run.Message != program.Message:
                await database.Runs.Where(stored => stored.Id == run.Id && stored.Launches == run.Launches && stored.Status == RunStatus.Queued)
                    .ExecuteUpdateAsync(set => set.SetProperty(stored => stored.Message, program.Message), cancellationToken);
                break;
        }
    }

    private async Task StartAgainAsync(StoredRun run, string? reason, CancellationToken cancellationToken)
    {
        var hasStarted = run.Status == RunStatus.Running;
        if (hasStarted ? run.Attempt - run.ForgivenAttempts >= options.Limits.Attempts : run.FailedLaunches + 1 >= FailedLaunches)
            await runs.FinishAsync(run, RunStatus.Failed, $"{reason} The server has tried it often enough.", cancellationToken);
        else if (hasStarted)
            await runs.RequeueLostAsync(run, $"{reason} The run starts again.", cancellationToken);
        else
            // Trying it again at once would not help, because the cause is the platform.
            await runs.RequeueUnstartedAsync(run, $"{reason} The server tries it again.", FirstRetry * Math.Pow(RetryFactor, run.FailedLaunches), cancellationToken);
    }

    private async Task LaunchNextAsync(RunDatabase database, List<StoredRun> seen, CancellationToken cancellationToken)
    {
        var platform = await launcher.GetCapacityAsync(cancellationToken);
        var capacity = new Capacity(options.Launcher.Cores ?? platform.Cores, options.Launcher.MemoryMegabytes ?? platform.MemoryMegabytes);
        if (seen.Sum(run => run.Cores) >= capacity.Cores)
            return;

        var waiting = await ReadWaitingAsync(database, cancellationToken);
        if (waiting.Count == 0)
            return;
        // Read after the waiting ones, because another replica can have started some of these in between.
        var launched = await ReadLaunchedAsync(database, cancellationToken);
        var started = launched.Select(run => run.Id).ToHashSet();
        var next = StartOrder.Choose(launched, [.. waiting.Where(run => !started.Contains(run.Id))], capacity, options.Launcher.Programs);
        var references = await database.Images.AsNoTracking().Where(image => image.Status == ImageStatus.Ready).ToDictionaryAsync(image => image.Id, image => image.Reference, cancellationToken);
        await Parallel.ForEachAsync(next, InParallel(cancellationToken), (run, token) => LaunchRunAsync(run, references.GetValueOrDefault(run.ImageId), token));
    }

    // The first runs of each user, because one of them can have more runs waiting than the server can look at.
    private async Task<List<StoredRun>> ReadWaitingAsync(RunDatabase database, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var waiting = database.Runs.AsNoTracking()
            .Where(run => run.Status == RunStatus.Queued && run.Launched == null && (run.NotBefore == null || run.NotBefore < now));
        var users = await waiting.Select(run => new { run.Project, run.Owner }).Distinct().ToListAsync(cancellationToken);
        var first = new List<StoredRun>();
        foreach (var user in users)
        {
            first.AddRange(await waiting.Where(run => run.Project == user.Project && run.Owner == user.Owner)
                .OrderByDescending(run => run.Priority).ThenBy(run => run.Id)
                .Take(options.Launcher.Programs)
                .ToListAsync(cancellationToken));
        }
        return first;
    }

    private async ValueTask LaunchRunAsync(StoredRun run, string? reference, CancellationToken cancellationToken)
    {
        if (reference is null)
        {
            await runs.FinishAsync(run, RunStatus.Failed, "The image is not approved any more.", cancellationToken);
            return;
        }

        // Stored before the start. If the server stops in between, the program is missing and the run starts again.
        var token = ProgramToken.Create();
        var tokenHash = ProgramToken.Hash(token);
        var now = clock.GetUtcNow().UtcDateTime;
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var changed = await database.Runs
            .Where(stored => stored.Id == run.Id && stored.Launches == run.Launches && stored.Launched == null && stored.Status == RunStatus.Queued)
            .ExecuteUpdateAsync(set => set
                .SetProperty(stored => stored.Launches, run.Launches + 1)
                .SetProperty(stored => stored.Launched, now)
                .SetProperty(stored => stored.Message, (string?)null)
                .SetProperty(stored => stored.TokenHash, tokenHash), cancellationToken);
        if (changed == 0)
            return;

        run.Launches++;
        try
        {
            await launcher.StartAsync(new Launch(
                NameOf(run),
                reference,
                "run",
                $"{options.Launcher.WorkerUrl.TrimEnd('/')}/worker/runs/{run.Id}",
                token,
                run.Cores,
                run.MemoryMegabytes,
                LastResort(run.MaximumSeconds),
                run.Project,
                run.Priority), cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogLaunchFailed(exception, run.Id);
            await StartAgainAsync(run, $"The platform did not start the run: {exception.Message}", cancellationToken);
        }
    }

    private async Task CheckImageAsync(
        RunDatabase database, StoredImage image, Dictionary<string, LaunchedProgram> programs, DateTime listed, CancellationToken cancellationToken)
    {
        if (image.Launched is null)
        {
            await LaunchImageAsync(database, image, cancellationToken);
            return;
        }

        var isKnown = programs.TryGetValue(NameOf(image), out var program);
        if (program?.State == ProgramState.Waiting)
        {
            // Its time begins when it starts, because a cluster can need long to load an image or to find room for it.
            await database.Images.Where(stored => stored.Id == image.Id && stored.Launches == image.Launches && stored.Status == ImageStatus.Checking)
                .ExecuteUpdateAsync(set => set.SetProperty(stored => stored.Launched, listed).SetProperty(stored => stored.Message, program.Message), cancellationToken);
            return;
        }

        var hasEnded = program?.State is ProgramState.Ended or ProgramState.Lost;
        var isMissing = !isKnown && image.Launched + StartTime < listed;
        if (!hasEnded && !isMissing && !IsOver(image.Launched.Value, CheckSeconds))
            return;
        await FailAsync(database, image, $"The image does not describe itself. {program?.Message}".TrimEnd(), cancellationToken);
    }

    private async Task LaunchImageAsync(RunDatabase database, StoredImage image, CancellationToken cancellationToken)
    {
        var token = ProgramToken.Create();
        var tokenHash = ProgramToken.Hash(token);
        var now = clock.GetUtcNow().UtcDateTime;
        var changed = await database.Images
            .Where(stored => stored.Id == image.Id && stored.Launches == image.Launches && stored.Launched == null)
            .ExecuteUpdateAsync(set => set
                .SetProperty(stored => stored.Launches, image.Launches + 1)
                .SetProperty(stored => stored.Launched, now)
                .SetProperty(stored => stored.TokenHash, tokenHash), cancellationToken);
        if (changed == 0)
            return;

        image.Launches++;
        try
        {
            await launcher.StartAsync(new Launch(
                NameOf(image),
                image.Reference,
                "describe",
                $"{options.Launcher.WorkerUrl.TrimEnd('/')}/worker/images/{Uri.EscapeDataString(image.Id)}",
                token,
                Cores: 1,
                CheckMemoryMegabytes,
                LastResort(CheckSeconds),
                AccessOptions.DefaultProject,
                RunPriority.High), cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            await FailAsync(database, image, $"The platform did not start the image: {exception.Message}", cancellationToken);
        }
    }

    // When the platform ends a program that the server did not end. A finished one can still wait for the server to return.
    private static double LastResort(double maximumSeconds) => maximumSeconds + (OverTime + ServerProtocol.Patience).TotalSeconds;

    private static async Task FailAsync(RunDatabase database, StoredImage image, string message, CancellationToken cancellationToken)
    {
        await database.Images.Where(stored => stored.Id == image.Id && stored.Launches == image.Launches && stored.Status == ImageStatus.Checking)
            .ExecuteUpdateAsync(set => set.SetProperty(stored => stored.Status, ImageStatus.Failed).SetProperty(stored => stored.Message, message), cancellationToken);
    }

    private async Task<bool> IsNeededAsync(string program, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        if (program.Split('-') is ["hl", var id, var launch] && Guid.TryParseExact(id, "N", out var run) && int.TryParse(launch, CultureInfo.InvariantCulture, out var launches))
            return await database.Runs.AnyAsync(stored => stored.Id == run && stored.Launches == launches && stored.Launched != null
                && (stored.Status == RunStatus.Queued || stored.Status == RunStatus.Running), cancellationToken);
        var checking = await database.Images.AsNoTracking().Where(image => image.Status == ImageStatus.Checking).ToListAsync(cancellationToken);
        return checking.Exists(image => NameOf(image) == program);
    }

    [LoggerMessage(LogLevel.Error, "The server could not compare its runs with the platform.")]
    private partial void LogCheckFailed(Exception exception);

    [LoggerMessage(LogLevel.Error, "The server could not check the program {Program}.")]
    private partial void LogProgramFailed(Exception exception, string program);

    [LoggerMessage(LogLevel.Warning, "The platform did not start the run {Run}.")]
    private partial void LogLaunchFailed(Exception exception, Guid run);
}
