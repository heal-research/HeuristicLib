using System.Globalization;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HEAL.HeuristicLib.Server;

/// <summary>Rows of a table that replace what the client has from the first one on.</summary>
/// <remarks>
/// Rows usually follow those of the previous event. When a program was lost, its run starts again and the first event of the new
/// program begins at row 0.
/// </remarks>
/// <param name="Result">The name of the table.</param>
/// <param name="FirstRow">The position of the first of these rows in the table.</param>
/// <param name="Rows">The new rows.</param>
public sealed record RowsEvent(string Result, int FirstRow, ValueArray<ValueArray<object>> Rows);

public sealed record StatusEvent(RunStatus Status, string? Message);

/// <summary>Sends the progress of a run as server-sent events.</summary>
/// <remarks>
/// Each connection reads the database at its own pace, so it does not matter which replica a client or a program reaches. The
/// identifier of an event says what the client has received up to it. A client that reconnects sends the last one back.
/// </remarks>
public static class RunEvents
{
    private const int LargestEvent = 200;
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(500);

    public static async Task<Results<ServerSentEventsResult<object>, NoContent, NotFound>> FollowAsync(
        Guid id,
        RunReader reader,
        IDbContextFactory<RunDatabase> databases,
        IHostApplicationLifetime lifetime,
        ServerOptions options,
        HttpContext context,
        [FromHeader(Name = "Last-Event-ID")] string? lastEventId,
        CancellationToken cancellationToken)
    {
        if (await reader.FindAsync(id, AccessSetup.GetUser(context.User, options.Access), cancellationToken) is not StoredRun run)
            return TypedResults.NotFound();

        var position = Position.Read(lastEventId);
        // Browsers reconnect when a stream ends. This status tells them to stop.
        if (position.Status == run.Status && position.Attempt == run.Attempt && RunStore.IsFinal(run.Status))
            return TypedResults.NoContent();
        return TypedResults.ServerSentEvents(ReadAsync(id, position, databases, lifetime.ApplicationStopping, cancellationToken));
    }

    private static async IAsyncEnumerable<SseItem<object>> ReadAsync(
        Guid id, Position position, IDbContextFactory<RunDatabase> databases, CancellationToken stopping, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (!stopping.IsCancellationRequested)
        {
            await using var database = await databases.CreateDbContextAsync(cancellationToken);
            // Read before the rows, so that all rows precede the final status.
            var run = await database.Runs.Where(stored => stored.Id == id)
                .Select(stored => new { stored.Status, stored.Message, stored.Attempt }).SingleOrDefaultAsync(cancellationToken);
            if (run is null)
                yield break;

            if (run.Attempt != position.Attempt)
                position = position with { Attempt = run.Attempt, LastRows = 0 };
            List<StoredRows> rows;
            do
            {
                var last = position.LastRows;
                rows = await database.Rows.AsNoTracking()
                    .Where(stored => stored.RunId == id && stored.Attempt == run.Attempt && stored.Id > last)
                    .OrderBy(stored => stored.Id).Take(LargestEvent).ToListAsync(cancellationToken);
                foreach (var table in rows.GroupBy(stored => stored.Table))
                {
                    // Only the last event of a group may name all of its rows as received.
                    if (table.Key == rows[^1].Table)
                        continue;
                    yield return new SseItem<object>(Combine(table), "rows") { EventId = position.ToString() };
                }
                if (rows.Count > 0)
                {
                    position = position with { LastRows = rows[^1].Id };
                    yield return new SseItem<object>(Combine(rows.Where(stored => stored.Table == rows[^1].Table)), "rows") { EventId = position.ToString() };
                }
            } while (rows.Count == LargestEvent);

            if (run.Status != position.Status || run.Message != position.Message)
            {
                position = position with { Status = run.Status, Message = run.Message };
                yield return new SseItem<object>(new StatusEvent(run.Status, run.Message), "status") { EventId = position.ToString() };
            }

            if (RunStore.IsFinal(run.Status))
                yield break;
            await Task.Delay(Interval, cancellationToken);
        }
    }

    private static RowsEvent Combine(IEnumerable<StoredRows> rows)
    {
        var stored = rows.ToList();
        return new RowsEvent(stored[0].Table, stored[0].FirstRow, [.. stored.SelectMany(part => RunReader.ReadRows(part.Rows))]);
    }

    // What a client has received: the status, the attempt and the last stored rows. The message is not part of the text.
    private sealed record Position(RunStatus? Status, string? Message, int Attempt, long LastRows)
    {
        private static readonly Position Start = new(null, null, 0, 0);

        public static Position Read(string? eventId)
        {
            if (eventId?.Split(':') is not [var status, var attempt, var rows]
                || !int.TryParse(attempt, NumberStyles.None, CultureInfo.InvariantCulture, out var lastAttempt)
                || !long.TryParse(rows, NumberStyles.None, CultureInfo.InvariantCulture, out var lastRows))
                return Start;
            return new Position(Enum.TryParse<RunStatus>(status, out var last) ? last : null, null, lastAttempt, lastRows);
        }

        public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Status}:{Attempt}:{LastRows}");
    }
}
