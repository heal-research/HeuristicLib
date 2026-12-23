using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;

namespace HEAL.HeuristicLib.Samples.RestApi;

public sealed record ProblemInfo(string Id, string Candidate, int Dimension, ValueArray<ObjectiveDirection> Objectives);

/// <param name="Configuration">The draft that contains the slot, or null to ask for the root.</param>
/// <param name="Path">The slot to fill, such as <c>Mutator</c>, or null to ask for the root.</param>
public sealed record CompatibleRequest(ConfigurationDocument? Configuration = null, string? Path = null);

/// <summary>The HTTP endpoints. They translate requests, and the catalog and the run store do the work.</summary>
public static class SearchApi
{
    /// <summary>Creates the server, which accepts connections from this computer only.</summary>
    /// <param name="port">The port to listen on, or 0 for any free port.</param>
    /// <param name="limits">What the host allows, whatever a client requests.</param>
    public static WebApplication Create(int port, RunLimits limits)
    {
        SearchDomain.Catalog.Validate().ThrowIfInvalid();

        var builder = WebApplication.CreateSlimBuilder();
        // There is no authentication, so the server must stay unreachable from other computers. The host names keep a web
        // page from reaching it under a domain of its own.
        builder.WebHost.ConfigureKestrel(kestrel => ListenLocally(kestrel, port));
        builder.Configuration["AllowedHosts"] = "localhost;127.0.0.1;[::1]";
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        builder.Services.AddSingleton(_ => new RunStore(limits));
        builder.Services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));
        AddErrorResponses(builder.Services);

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        MapConfigurations(app);
        MapRuns(app);
        return app;
    }

    // Listens on IPv4 and IPv6, because a client on Windows that tries the other one first loses two seconds per connection.
    // Kestrel can choose a free port for a single address only.
    private static void ListenLocally(Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions kestrel, int port)
    {
        if (port == 0)
            kestrel.Listen(IPAddress.Loopback, port);
        else
            kestrel.ListenLocalhost(port);
    }

    private static void ConfigureJson(JsonSerializerOptions options)
    {
        // A request without a required field is malformed, instead of reaching an endpoint with a null.
        options.RespectRequiredConstructorParameters = true;
        options.RespectNullableAnnotations = true;
        options.NumberHandling = JsonNumberHandling.Strict;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new RealConverter());
    }

    // Answers a malformed request with status 400 and the location that the JSON reader reports.
    private static void AddErrorResponses(IServiceCollection services)
    {
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        services.Configure<ExceptionHandlerOptions>(options => options.StatusCodeSelector = exception =>
            exception is BadHttpRequestException badRequest ? badRequest.StatusCode : StatusCodes.Status500InternalServerError);
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            if (context.Exception is BadHttpRequestException exception)
                context.ProblemDetails.Detail = (exception.InnerException ?? exception).Message;
        });
    }

    private static void MapConfigurations(WebApplication app)
    {
        var catalog = SearchDomain.Catalog;

        app.MapGet("/problems", () => SearchDomain.Problems.Select(problem => new ProblemInfo(
            problem.Key, nameof(RealVector), problem.Value.SearchSpace.Length, [.. problem.Value.Objective.Directions])));

        app.MapGet("/components", () => catalog.Types.Keys.Order(StringComparer.Ordinal).Select(catalog.Describe));

        app.MapGet("/components/{id}", Results<ContentHttpResult, NotFound> (string id) =>
            catalog.Types.ContainsKey(id) ? Json(catalog.Describe(id).ToJson()) : TypedResults.NotFound());

        app.MapGet("/schema", () => TypedResults.Content(
            catalog.ToJsonSchema(SearchDomain.SearchType, SearchDomain.Execution), "application/schema+json"));

        app.MapPost("/configurations/compatible", FindCompatible);

        // An invalid draft is an answer, not an error.
        app.MapPost("/configurations/check", (ConfigurationDocument configuration) =>
            catalog.CheckBuild(configuration, SearchDomain.SearchType));
    }

    private static Results<ContentHttpResult, ProblemHttpResult> FindCompatible(CompatibleRequest request)
    {
        var catalog = SearchDomain.Catalog;
        if (request.Configuration is null && request.Path is null)
            return Json(catalog.FindCompatible(SearchDomain.SearchType, SearchDomain.Execution).ToJson());
        if (request.Configuration is null || request.Path is null)
            return Rejected("Send the configuration together with the path of a slot, or neither to ask for the root.");

        try
        {
            return Json(catalog.FindCompatible(request.Configuration, request.Path, SearchDomain.SearchType, SearchDomain.Execution).ToJson());
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            // The path names no child slot, or the draft cannot be described up to it.
            return Rejected(exception.Message);
        }
    }

    private static void MapRuns(WebApplication app)
    {
        app.MapPost("/runs", Submit);

        app.MapGet("/runs", (RunStore store) => store.All.Select(run => run.Info));

        var run = app.MapGroup("/runs/{id:guid}");

        run.MapGet("", Results<Ok<RunInfo>, NotFound> (Guid id, RunStore store) =>
            store.Find(id) is HostedRun found ? TypedResults.Ok(found.Info) : TypedResults.NotFound());

        run.MapDelete("", Results<NoContent, NotFound> (Guid id, RunStore store) =>
            store.Remove(id) ? TypedResults.NoContent() : TypedResults.NotFound());

        run.MapPost("/pause", (Guid id, RunStore store) => Control(store.Find(id), found => found.Pause()));
        run.MapPost("/resume", (Guid id, RunStore store) => Control(store.Find(id), found => found.Start()));
        run.MapPost("/cancel", (Guid id, RunStore store) => Control(store.Find(id), found => found.Cancel()));

        run.MapGet("/results", Results<Ok<ValueArray<Result>>, NotFound> (Guid id, RunStore store) =>
            store.Find(id) is HostedRun found ? TypedResults.Ok(found.Results.Snapshot()) : TypedResults.NotFound());

        run.MapGet("/results/{name}", Results<Ok<Result>, NotFound> (Guid id, string name, RunStore store) =>
            store.Find(id)?.Results.Find(name) is Result result ? TypedResults.Ok(result) : TypedResults.NotFound());

        run.MapGet("/events", RunEvents.Follow);
    }

    private static Results<Created<RunInfo>, UnprocessableEntity<ValidationReport>, ProblemHttpResult> Submit(RunRequest request, RunStore store)
    {
        if (!SearchDomain.Problems.TryGetValue(request.Problem, out var problem))
            return Rejected($"Unknown problem '{request.Problem}'.");

        var (algorithm, report) = Build(request.Configuration, problem);
        if (algorithm is null)
            return TypedResults.UnprocessableEntity(report);

        return store.Submit(request, algorithm, problem) is HostedRun run
            ? TypedResults.Created($"/runs/{run.Id}", run.Info)
            : TypedResults.Problem("The host stores no further unfinished runs.", statusCode: StatusCodes.Status429TooManyRequests);
    }

    // The document check constructs nothing. Construction and the check against the problem can still reject the configuration.
    private static (IAlgorithm<RealVector, PopulationState<RealVector>>? Algorithm, ValidationReport Report) Build(
        ConfigurationDocument configuration, TestFunctionProblem problem)
    {
        var report = SearchDomain.Catalog.CheckBuild(configuration, SearchDomain.SearchType);
        if (!report.IsValid)
            return (null, report);

        try
        {
            var algorithm = (IAlgorithm<RealVector, PopulationState<RealVector>>)SearchDomain.Catalog.Build(configuration, SearchDomain.SearchType);
            report = algorithm.Validate(problem);
            return (report.IsValid ? algorithm : null, report);
        }
        catch (InvalidOperationException exception)
        {
            return (null, new ValidationReport([new ValidationDiagnostic(ValidationCodes.InvalidConfiguration, new ValidationLocation([]), exception.Message)]));
        }
    }

    // A pause takes effect after the iteration in progress, so the answer can still show a running run.
    private static Results<Accepted<RunInfo>, NotFound, ProblemHttpResult> Control(HostedRun? run, Func<HostedRun, bool> request)
    {
        if (run is null)
            return TypedResults.NotFound();
        return request(run)
            ? TypedResults.Accepted($"/runs/{run.Id}", run.Info)
            : TypedResults.Problem("The run has finished.", statusCode: StatusCodes.Status409Conflict);
    }

    private static ContentHttpResult Json(string json) => TypedResults.Content(json, "application/json");

    private static ProblemHttpResult Rejected(string reason) => TypedResults.Problem(reason, statusCode: StatusCodes.Status400BadRequest);
}
