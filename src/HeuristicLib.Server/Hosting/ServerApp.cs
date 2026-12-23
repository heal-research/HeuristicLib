using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration.Memory;
using Microsoft.OpenApi;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace HEAL.HeuristicLib.Server;

/// <summary>Assembles the server.</summary>
public static class ServerApp
{
    private const string ReadyTag = "ready";

    private static readonly KeyValuePair<string, string?>[] Defaults =
    [
#pragma warning disable S5332 // The address does not leave this computer.
        new("Urls", "http://localhost:5080"),
#pragma warning restore S5332
        new("Logging:LogLevel:Default", "Information"),
        new("Logging:LogLevel:Microsoft.AspNetCore", "Warning"),
        new("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Warning"),
        new("Logging:LogLevel:System.Net.Http.HttpClient", "Warning")
    ];

    /// <param name="args">The settings from the command line.</param>
    /// <param name="configure">Changes the server, for example with an <see cref="ILauncher"/> for another platform.</param>
    public static async Task<WebApplication> CreateAsync(string[] args, Action<IServiceCollection>? configure = null)
    {
        // The web page and the settings lie beside the program, wherever it is started from.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });
        // Every other source of settings comes later and wins.
        builder.Configuration.Sources.Insert(0, new MemoryConfigurationSource { InitialData = Defaults });
        var options = builder.Configuration.Get<ServerOptions>() ?? new ServerOptions();
        ConfigureServer(builder, options);
        ConfigureServices(builder.Services, options);
        ConfigureMonitoring(builder);
        configure?.Invoke(builder.Services);

        var app = builder.Build();
        app.Services.GetRequiredService<ServerIdentity>().Name =
            await app.Services.GetRequiredService<IDbContextFactory<RunDatabase>>().PrepareAsync(CancellationToken.None);
        MapEndpoints(app, options);
        return app;
    }

    private static void ConfigureServer(WebApplicationBuilder builder, ServerOptions options)
    {
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = options.Limits.RequestMegabytes * 1024L * 1024);
        if (options.Access.Mode == AccessMode.Anonymous && builder.Configuration["AllowedHosts"] is null)
            // Keeps a web page from reaching the server under a domain of its own.
            builder.Configuration["AllowedHosts"] = $"localhost;127.0.0.1;[::1];{new Uri(options.Launcher.WorkerUrl).Host}";
    }

    private static void ConfigureServices(IServiceCollection services, ServerOptions options)
    {
        services.AddSingleton(options);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ServerIdentity>();
        services.AddSingleton<ServerMetrics>();
        services.AddSingleton<DispatcherSignal>();
        services.AddRunDatabase(options.Database);
        services.AddSingleton<ImageStore>();
        services.AddSingleton<RunStore>();
        services.AddSingleton<RunReader>();
        services.AddSingleton<RunRules>();
        services.AddSingleton<Requests>();
        services.AddHttpClient();
        services.AddSingleton<ImageRegistries>();
        switch (options.Launcher.Kind)
        {
            case LauncherKind.Docker:
                services.AddSingleton<ILauncher, DockerLauncher>();
                break;
            case LauncherKind.Kubernetes:
                services.AddSingleton<ILauncher, KubernetesLauncher>();
                break;
            case LauncherKind.Process:
                services.AddSingleton<ILauncher, ProcessLauncher>();
                break;
        }
        services.AddHostedService<Dispatcher>();
        services.AddHostedService<ConfiguredImages>();
        services.AddHostedService<Cleanup>();

        services.AddAccess(options);
        services.AddHealthChecks().AddDbContextCheck<RunDatabase>(tags: [ReadyTag]);
        services.ConfigureHttpJsonOptions(json => ServerJson.Configure(json.SerializerOptions));
        services.AddOpenApi(openApi => openApi.AddSchemaTransformer<CollectionSchemas>().AddDocumentTransformer((document, _, _) =>
        {
            Describe(document, options);
            return Task.CompletedTask;
        }));
        AddErrorResponses(services);
    }

    private static void Describe(OpenApiDocument document, ServerOptions options)
    {
        const string Scheme = "Bearer";
        document.Info.Title = "HeuristicLib runs";
        if (options.Access.Mode == AccessMode.Anonymous)
            return;
        document.AddComponent<IOpenApiSecurityScheme>(Scheme, new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = Scheme });
        document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(Scheme, document)] = [] }];
    }

    // The collector comes from the standard variable OTEL_EXPORTER_OTLP_ENDPOINT. Nothing is sent without it.
    private static void ConfigureMonitoring(WebApplicationBuilder builder)
    {
        if (string.IsNullOrEmpty(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            return;
        builder.Logging.AddOpenTelemetry(logging => logging.IncludeFormattedMessage = true);
        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics.AddMeter(ServerMetrics.Name).AddAspNetCoreInstrumentation().AddRuntimeInstrumentation())
            .WithTracing(tracing => tracing.AddAspNetCoreInstrumentation(requests =>
                requests.Filter = context => !context.Request.Path.StartsWithSegments("/health")).AddNpgsql())
            .UseOtlpExporter();
    }

    // Answers a malformed request with status 400 and the location that the JSON reader reports.
    private static void AddErrorResponses(IServiceCollection services)
    {
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        services.Configure<ExceptionHandlerOptions>(options =>
        {
            options.StatusCodeSelector = exception =>
                exception is BadHttpRequestException badRequest ? badRequest.StatusCode : StatusCodes.Status500InternalServerError;
            // The mistake of a client is not an error of the server.
            options.SuppressDiagnosticsCallback = context => context.Exception is BadHttpRequestException;
        });
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            if (context.Exception is BadHttpRequestException exception)
                context.ProblemDetails.Detail = (exception.InnerException ?? exception).Message;
        });
    }

    private static void MapEndpoints(WebApplication app, ServerOptions options)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        if (options.Launcher.WorkerPort is int workerPort)
            app.Use((context, next) => SeparatePortsAsync(context, next, workerPort));
        app.Use(RejectOtherSitesAsync);
        app.UseDefaultFiles();
        // Browsers ask whether a file has changed, so a page never mixes the files of two versions.
        app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache" });
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapHealthChecks("/health/live", new() { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains(ReadyTag) }).AllowAnonymous();
        app.MapOpenApi().AllowAnonymous();
        app.MapSignIn(options);
        app.MapClients(options);
        app.MapWorkers();
    }

    private static Task SeparatePortsAsync(HttpContext context, RequestDelegate next, int workerPort)
    {
        if (context.Connection.LocalPort == workerPort == context.Request.Path.StartsWithSegments(WorkerApi.Path))
            return next(context);
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }

    // Browsers say where a request comes from. A page of another site must not cancel runs with the rights of its visitor.
    private static Task RejectOtherSitesAsync(HttpContext context, RequestDelegate next)
    {
        if (HttpMethods.IsGet(context.Request.Method) || context.Request.Headers["Sec-Fetch-Site"].ToString() is not ("cross-site" or "same-site"))
            return next(context);
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
