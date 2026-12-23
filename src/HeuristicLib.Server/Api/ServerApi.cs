using HEAL.HeuristicLib.Worker;
using Microsoft.AspNetCore.Http.HttpResults;

namespace HEAL.HeuristicLib.Server;

/// <summary>The HTTP endpoints for clients.</summary>
public static class ServerApi
{
    public static void MapClients(this WebApplication app, ServerOptions options)
    {
        var clients = app.MapGroup("");
        if (options.Access.Mode != AccessMode.Anonymous)
            clients.ProducesProblem(StatusCodes.Status401Unauthorized);
        MapImages(clients.MapGroup("/images").WithTags("Images"));
        MapRuns(clients.MapGroup("/runs").WithTags("Runs"));
        MapBatches(clients.MapGroup("/batches").WithTags("Batches"));
    }

    private static void MapImages(RouteGroupBuilder group)
    {
        group.MapGet("", async (ImageStore images, CancellationToken cancellationToken) =>
            (await images.ListAsync(cancellationToken)).Select(image => new ImageSummary(
                image.Id, image.Name, image.Status, [.. image.Description?.Problems.Select(problem => problem.Id) ?? []], image.Message)))
            .WithName("ListImages").WithSummary("Lists the approved images. When a name was approved again, its latest image comes first.");

        group.MapGet("/{id}", async Task<Results<Ok<ImageInfo>, NotFound>> (string id, ImageStore images, CancellationToken cancellationToken) =>
            await images.FindAsync(id, cancellationToken) is ImageInfo image ? TypedResults.Ok(image) : TypedResults.NotFound())
            .WithName("GetImage").WithSummary("Describes the problems of an image, with the JSON Schema of the configurations for each of them.");

        group.MapPost("", async Task<Results<Accepted<ImageInfo>, ProblemHttpResult>> (ImageRequest request, ImageStore images, CancellationToken cancellationToken) =>
        {
            try
            {
                var image = await images.ApproveAsync(request.Name, cancellationToken);
                return TypedResults.Accepted($"/images/{image.Id}", image);
            }
            catch (InvalidOperationException exception)
            {
                return Rejected(exception.Message);
            }
        }).RequireAuthorization(AccessSetup.AdministratorPolicy)
            .WithName("ApproveImage").WithSummary("Approves the image that a name refers to at the moment, and asks it what it can run. Needs an administrator.")
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapDelete("/{id}", async Task<Results<NoContent, NotFound>> (string id, ImageStore images, CancellationToken cancellationToken) =>
            await images.WithdrawAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound())
            .RequireAuthorization(AccessSetup.AdministratorPolicy)
            .WithName("WithdrawImage").WithSummary("Withdraws the approval of an image. Runs that already execute continue. Needs an administrator.")
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }

    private static void MapRuns(RouteGroupBuilder group)
    {
        group.MapPost("", async Task<Results<Created<RunInfo>, ProblemHttpResult>> (RunRequest request, Requests requests, HttpContext context, CancellationToken cancellationToken) =>
        {
            var (_, runs, problem) = await requests.SubmitAsync([request], null, context.User, cancellationToken);
            return problem ?? (Results<Created<RunInfo>, ProblemHttpResult>)TypedResults.Created($"/runs/{runs[0].Id}", runs[0]);
        }).WithName("SubmitRun").WithSummary("Submits a run.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge).ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapGet("", async Task<Results<Ok<IReadOnlyList<RunInfo>>, ProblemHttpResult>> (
            Requests requests, HttpContext context, Guid? batch, string? status, string? project, Guid? before, int? limit, CancellationToken cancellationToken) =>
        {
            // A query is not JSON, so the names of a status need this step to be the same as in the answers.
            RunStatus? wanted = Enum.GetNames<RunStatus>().Contains(status, StringComparer.OrdinalIgnoreCase) ? Enum.Parse<RunStatus>(status!, ignoreCase: true) : null;
            if (status is not null && wanted is null)
                return Rejected($"Unknown status '{status}'.");
            if (CheckLimit(limit) is string problem)
                return Rejected(problem);
            return TypedResults.Ok(await requests.ListAsync(new RunFilter(batch, wanted, project, before, limit ?? RunFilter.DefaultLimit), context.User, cancellationToken));
        }).WithName("ListRuns")
            .WithSummary("Lists the runs that the user can see, the latest first. The last identifier as 'before' leads to the next ones.")
            .WithDescription("Returns 100 runs unless 'limit' names another number up to 1000.")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/{id:guid}", async Task<Results<Ok<RunInfo>, NotFound>> (Guid id, Requests requests, RunReader reader, HttpContext context, CancellationToken cancellationToken) =>
            await requests.FindAsync(id, context.User, cancellationToken) is StoredRun run
                ? TypedResults.Ok(await reader.DescribeAsync(run, cancellationToken))
                : TypedResults.NotFound())
            .WithName("GetRun").WithSummary("Shows where a run stands, and what the client submitted.");

        group.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound, ForbidHttpResult>> (Guid id, Requests requests, RunStore runs, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (await requests.FindAsync(id, context.User, cancellationToken) is not StoredRun run)
                return TypedResults.NotFound();
            if (!requests.CanChange(run.Owner, context.User))
                return TypedResults.Forbid();
            await runs.DeleteAsync(id, cancellationToken);
            return TypedResults.NoContent();
        }).WithName("DeleteRun").WithSummary("Deletes a run and its results, and ends it when it still executes.")
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/{id:guid}/cancel", (Guid id, Requests requests, HttpContext context, CancellationToken cancellationToken) =>
            requests.CancelAsync(id, context.User, cancellationToken))
            .WithName("CancelRun").WithSummary("Ends a run. Its results so far stay readable.")
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPost("/{id:guid}/restart", (Guid id, Requests requests, HttpContext context, CancellationToken cancellationToken) =>
            requests.RestartAsync(id, context.User, cancellationToken))
            .WithName("RestartRun").WithSummary("Runs a finished run again from its beginning. The new results replace the old ones.")
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapGet("/{id:guid}/history", async Task<Results<Ok<IReadOnlyList<RunChange>>, NotFound>> (Guid id, Requests requests, RunReader reader, HttpContext context, CancellationToken cancellationToken) =>
            await requests.FindAsync(id, context.User, cancellationToken) is not null
                ? TypedResults.Ok(await reader.ReadChangesAsync(id, cancellationToken))
                : TypedResults.NotFound())
            .WithName("GetRunHistory").WithSummary("Lists what happened to a run, the oldest change first.");

        group.MapGet("/{id:guid}/results", async Task<Results<Ok<ValueArray<Result>>, NotFound>> (Guid id, Requests requests, RunReader reader, HttpContext context, CancellationToken cancellationToken) =>
            await requests.FindAsync(id, context.User, cancellationToken) is StoredRun run
                ? TypedResults.Ok(await reader.ReadResultsAsync(run, cancellationToken))
                : TypedResults.NotFound())
            .WithName("GetRunResults").WithSummary("Returns the results of a run so far.");

        group.MapGet("/{id:guid}/results/{name}", async Task<Results<Ok<Result>, NotFound>> (Guid id, string name, Requests requests, RunReader reader, HttpContext context, CancellationToken cancellationToken) =>
            await requests.FindAsync(id, context.User, cancellationToken) is StoredRun run
            && (await reader.ReadResultsAsync(run, cancellationToken)).FirstOrDefault(result => result.Name == name) is Result found
                ? TypedResults.Ok(found)
                : TypedResults.NotFound())
            .WithName("GetRunResult").WithSummary("Returns one result of a run so far, such as 'best-quality' or 'best-solution'.");

        group.MapGet("/{id:guid}/events", RunEvents.FollowAsync)
            .WithName("FollowRun").WithSummary("Follows a run until its end with server-sent events.")
            .WithDescription("""
                The event 'status' has the data {"status":"running","message":"…"}. The event 'rows' has the data
                {"result":"best-quality","firstRow":0,"rows":[[100,0.5]]}, and its rows replace those from 'firstRow' on. A client that sends
                the last identifier as 'Last-Event-ID' continues there. The status 204 tells a client that it has everything.
                """);
    }

    private static void MapBatches(RouteGroupBuilder group)
    {
        group.MapPost("", async Task<Results<Created<BatchInfo>, ProblemHttpResult>> (BatchRequest request, Requests requests, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (request.Runs.IsEmpty)
                return Rejected("A batch needs at least one run.");
            if (request.Runs.Any(run => run is null))
                return Rejected("A run of the batch is null.");
            var (batch, _, problem) = await requests.SubmitAsync(request.Runs, request.Name, context.User, cancellationToken);
            return problem ?? (Results<Created<BatchInfo>, ProblemHttpResult>)TypedResults.Created($"/batches/{batch!.Id}", batch);
        }).WithName("SubmitBatch").WithSummary("Submits several runs as one unit. The server stores all of them or none.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge).ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapGet("", async Task<Results<Ok<IReadOnlyList<BatchInfo>>, ProblemHttpResult>> (
            Requests requests, HttpContext context, Guid? before, int? limit, CancellationToken cancellationToken) =>
            CheckLimit(limit) is string problem
                ? Rejected(problem)
                : TypedResults.Ok(await requests.ListBatchesAsync(before, limit ?? RunFilter.DefaultLimit, context.User, cancellationToken)))
            .WithName("ListBatches")
            .WithSummary("Lists the batches that the user can see, the latest first. The last identifier as 'before' leads to the next ones.")
            .WithDescription("Returns 100 batches unless 'limit' names another number up to 1000.")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/{id:guid}", async Task<Results<Ok<BatchInfo>, NotFound>> (Guid id, Requests requests, HttpContext context, CancellationToken cancellationToken) =>
            await requests.FindBatchAsync(id, context.User, cancellationToken) is BatchInfo batch ? TypedResults.Ok(batch) : TypedResults.NotFound())
            .WithName("GetBatch").WithSummary("Shows how many runs of a batch have each status.");

        group.MapGet("/{id:guid}/runs.csv", async Task<Results<ContentHttpResult, NotFound>> (Guid id, Requests requests, HttpContext context, CancellationToken cancellationToken) =>
            await requests.FindBatchAsync(id, context.User, cancellationToken) is not null
                ? TypedResults.Text(await requests.ExportAsync(id, context.User, cancellationToken), "text/csv")
                : TypedResults.NotFound())
            .WithName("ExportBatch").WithSummary("Exports a table with the labels, the seed and the quality of every run of a batch.")
            .Produces<string>(contentType: "text/csv");

        group.MapPost("/{id:guid}/cancel", (Guid id, Requests requests, RunStore runs, HttpContext context, CancellationToken cancellationToken) =>
            requests.ChangeBatchAsync(id, context.User, () => runs.CancelBatchAsync(id, cancellationToken), cancellationToken))
            .WithName("CancelBatch").WithSummary("Ends the unfinished runs of a batch.").ProducesProblem(StatusCodes.Status403Forbidden);
        group.MapPost("/{id:guid}/restart", (Guid id, Requests requests, HttpContext context, CancellationToken cancellationToken) =>
            requests.RestartBatchAsync(id, context.User, cancellationToken))
            .WithName("RestartBatch").WithSummary("Runs the failed and canceled runs of a batch again.")
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status429TooManyRequests);
        group.MapDelete("/{id:guid}", (Guid id, Requests requests, RunStore runs, HttpContext context, CancellationToken cancellationToken) =>
            requests.ChangeBatchAsync(id, context.User, () => runs.DeleteBatchAsync(id, cancellationToken), cancellationToken))
            .WithName("DeleteBatch").WithSummary("Deletes a batch with all its runs and their results.").ProducesProblem(StatusCodes.Status403Forbidden);
    }

    private static string? CheckLimit(int? limit)
    {
        return limit is < 1 or > RunFilter.LargestLimit ? $"The limit must be between 1 and {RunFilter.LargestLimit}." : null;
    }

    internal static ProblemHttpResult Rejected(string reason) => TypedResults.Problem(reason, statusCode: StatusCodes.Status400BadRequest);
}
