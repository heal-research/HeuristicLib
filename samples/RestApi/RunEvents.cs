using System.Globalization;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace HEAL.HeuristicLib.Samples.RestApi;

/// <summary>The rows that a table gained since the previous event.</summary>
/// <param name="Result">The name of the table.</param>
/// <param name="FirstRow">The position of the first of these rows in the table.</param>
/// <param name="Rows">The new rows.</param>
public sealed record RowsEvent(string Result, int FirstRow, ValueArray<ValueArray<object>> Rows);

public sealed record StatusEvent(RunStatus Status, string? Message);

/// <summary>Sends the progress of a run as server-sent events.</summary>
/// <remarks>
/// Each connection reads the run's results at its own pace. A slow client gets more rows in fewer events, and the host keeps
/// no queue for it. The identifier of an event says what the client has received up to it, such as <c>Running:120,40</c>
/// for the status and the number of rows of each table. A client that reconnects sends the last one back and continues there.
/// </remarks>
public static class RunEvents
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    public static Results<ServerSentEventsResult<object>, NoContent, NotFound> Follow(
        Guid id,
        RunStore store,
        IHostApplicationLifetime lifetime,
        [FromHeader(Name = "Last-Event-ID")] string? lastEventId,
        CancellationToken cancellationToken)
    {
        if (store.Find(id) is not HostedRun run)
            return TypedResults.NotFound();

        var (status, rows) = ReadPosition(lastEventId, run.Results.Tables);
        // Browsers reconnect when a stream ends. This status tells them to stop.
        if (status is RunStatus last && HostedRun.IsFinal(last))
            return TypedResults.NoContent();

        return TypedResults.ServerSentEvents(ReadAsync(run, status, rows, lifetime.ApplicationStopping, cancellationToken));
    }

    private static async IAsyncEnumerable<SseItem<object>> ReadAsync(
        HostedRun run, RunStatus? sentStatus, int[] sentRows, CancellationToken stopping, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var tables = run.Results.Tables;
        while (!stopping.IsCancellationRequested)
        {
            // Read before the rows, so that all rows precede the final status.
            var info = run.Info;
            for (var i = 0; i < tables.Count; i++)
            {
                if (tables[i].Count == sentRows[i])
                    continue;
                var rows = tables[i].RowsFrom(sentRows[i]);
                var data = new RowsEvent(tables[i].Name, sentRows[i], rows);
                sentRows[i] += rows.Count;
                yield return new SseItem<object>(data, "rows") { EventId = Position(sentStatus, sentRows) };
            }

            if (info.Status != sentStatus)
            {
                sentStatus = info.Status;
                yield return new SseItem<object>(new StatusEvent(info.Status, info.Message), "status") { EventId = Position(sentStatus, sentRows) };
            }

            if (HostedRun.IsFinal(info.Status))
                yield break;
            await Task.Delay(Interval, cancellationToken);
        }
    }

    private static string Position(RunStatus? status, int[] rows)
    {
        return $"{status}:{string.Join(',', rows)}";
    }

    // Starts from the beginning without a position, or with one that does not fit this run.
    private static (RunStatus? Status, int[] Rows) ReadPosition(string? lastEventId, ValueArray<LiveTable> tables)
    {
        var start = ((RunStatus?)null, new int[tables.Count]);
        if (lastEventId?.Split(':') is not [var statusText, var rowsText])
            return start;

        var counts = rowsText.Split(',');
        var rows = new int[tables.Count];
        if (counts.Length != rows.Length)
            return start;
        for (var i = 0; i < rows.Length; i++)
        {
            if (!int.TryParse(counts[i], NumberStyles.None, CultureInfo.InvariantCulture, out rows[i]) || rows[i] > tables[i].Count)
                return start;
        }

        return (Enum.TryParse<RunStatus>(statusText, out var status) ? status : null, rows);
    }
}
