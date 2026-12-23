using System.Text.Json;
using HEAL.HeuristicLib.Worker;
using Microsoft.AspNetCore.Http.HttpResults;

namespace HEAL.HeuristicLib.Server;

/// <summary>The HTTP endpoints for the programs that the server starts.</summary>
/// <remarks>
/// Each program has a token for its own run or image. Without a valid one, an endpoint answers that the run is gone, before it reads
/// what the program sends.
/// </remarks>
public static class WorkerApi
{
    public const string Path = "/worker";

    public static void MapWorkers(this WebApplication app)
    {
        var group = app.MapGroup(Path).AllowAnonymous().ExcludeFromDescription();

        group.MapPut("/images/{id}/description", async (string id, HttpRequest request, ImageStore images, CancellationToken cancellationToken) =>
        {
            var token = ProgramToken.HashOf(request);
            return await images.IsAskedAsync(id, token, cancellationToken)
                   && await images.DescribeAsync(id, token, await ReadAsync<WorkerDescription>(request, cancellationToken), cancellationToken)
                ? Results.NoContent()
                : Gone();
        });

        group.MapPost("/runs/{id:guid}/attempts", async (Guid id, HttpRequest request, RunStore runs, CancellationToken cancellationToken) =>
        {
            var token = ProgramToken.HashOf(request);
            return await runs.FindTablesAsync(id, token, cancellationToken) is not null
                   && await runs.BeginAttemptAsync(id, token, (await ReadAsync<AttemptRequest>(request, cancellationToken)).Key, cancellationToken) is AttemptStart start
                ? Results.Ok(start)
                : Gone();
        });

        group.MapPost("/runs/{id:guid}/attempts/{attempt:int}/messages",
            async (Guid id, int attempt, HttpRequest request, RunStore runs, CancellationToken cancellationToken) =>
            {
                var token = ProgramToken.HashOf(request);
                if (await runs.FindTablesAsync(id, token, cancellationToken) is not ValueArray<string> tables)
                    return Gone();
                var batch = await ReadAsync<MessageBatch>(request, cancellationToken);
                try
                {
                    return await runs.AppendAsync(id, attempt, token, tables, batch, cancellationToken) ? Results.NoContent() : Gone();
                }
                catch (InvalidDataException exception)
                {
                    return ServerApi.Rejected(exception.Message);
                }
            });
    }

    private static async Task<T> ReadAsync<T>(HttpRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await request.ReadFromJsonAsync<T>(cancellationToken) ?? throw new JsonException("The body is null.");
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new BadHttpRequestException("The body is malformed.", exception);
        }
    }

    private static StatusCodeHttpResult Gone() => TypedResults.StatusCode(StatusCodes.Status410Gone);
}
