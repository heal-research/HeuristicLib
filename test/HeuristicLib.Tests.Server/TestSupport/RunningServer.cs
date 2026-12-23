using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HEAL.HeuristicLib.Tests.Server;

// A server with a database of its own, and a client for it.
internal sealed class RunningServer : IAsyncDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly WebApplication app;
    private readonly string folder;

    private RunningServer(WebApplication app, string folder, HttpClient client)
    {
        this.app = app;
        this.folder = folder;
        Client = client;
    }

    public HttpClient Client { get; }

    public IServiceProvider Services => app.Services;

    // The identifier of the only image.
    public string Image { get; private set; } = "";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // Starts a server that runs a program from the folder of the tests, and waits until it knows the program.
    public static Task<RunningServer> StartAsync(string program, params string[] settings) => StartAsync(program, null, settings);

    public static async Task<RunningServer> StartAsync(string program, Action<IServiceCollection>? configure, params string[] settings)
    {
        // The programs find the server at a port that must be known before it starts.
        var port = FindFreePort();
        var path = Path.Combine(AppContext.BaseDirectory, program).Replace('\\', '/');
        var server = await StartOnPlatformAsync(configure,
            ["--Launcher:Kind=Process", $"--Launcher:WorkerUrl=http://localhost:{port}", $"--Urls=http://localhost:{port}", $"--Images:0={path}", .. settings]);
        server.Image = await server.WaitForImageAsync();
        return server;
    }

    // Starts a server on a platform of the test.
    public static async Task<RunningServer> StartOnPlatformAsync(Action<IServiceCollection>? configure, params string[] settings)
    {
        var folder = Directory.CreateTempSubdirectory("heuristiclib-server").FullName;
        var app = await ServerApp.CreateAsync(
            ["--Urls=http://127.0.0.1:0", $"--Database:ConnectionString=Data Source={Path.Combine(folder, "runs.db")};Pooling=False", "--Logging:LogLevel:Default=None", .. settings], configure);
        await app.StartAsync(Cancellation);
        return new RunningServer(app, folder, new HttpClient { BaseAddress = new Uri(app.Urls.First()) });
    }

    public void UseToken(string token) => Client.DefaultRequestHeaders.Authorization = token.Length == 0 ? null : new AuthenticationHeaderValue("Bearer", token);

    public async Task<JsonNode> GetAsync(string path) => (await Client.GetFromJsonAsync<JsonNode>(path, Cancellation))!;

    public async Task<HttpStatusCode> PostAsync(string path)
    {
        using var response = await Client.PostAsync(path, null, Cancellation);
        return response.StatusCode;
    }

    public Task<string> SubmitAsync(JsonObject request) => CreateAsync("/runs", request);

    public async Task<string> CreateAsync(string path, JsonObject request)
    {
        using var response = await Client.PostAsJsonAsync(path, request, Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Cancellation));
        return response.Headers.Location!.ToString();
    }

    public Task<JsonNode> WaitForEndAsync(string run) => WaitForAsync(run, info => (string)info["status"]! is "completed" or "canceled" or "failed");

    public async Task<JsonNode> WaitForAsync(string path, Func<JsonNode, bool> condition)
    {
        JsonNode? answer = null;
        await WaitUntilAsync($"the expected state of {path}", async () =>
        {
            answer = await GetAsync(path);
            return condition(answer);
        });
        return answer!;
    }

    // Waits for something that the server does in the background, and fails when it takes too long.
    public static async Task WaitUntilAsync(string expected, Func<Task<bool>> isReached)
    {
        var start = Stopwatch.GetTimestamp();
        while (!await isReached())
        {
            Stopwatch.GetElapsedTime(start).ShouldBeLessThan(Patience, $"Waited too long for: {expected}");
            await Task.Delay(20, Cancellation);
        }
    }

    // Reads the events of a run until its end.
    public async Task<List<(string Name, JsonNode Data)>> FollowAsync(string run)
    {
        await using var stream = await Client.GetStreamAsync($"{run}/events", Cancellation);
        return await SseParser.Create(stream).EnumerateAsync(Cancellation).Select(item => (item.EventType, JsonNode.Parse(item.Data)!)).ToListAsync(Cancellation);
    }

    // Builds a table from events, as a client does.
    public static JsonArray RowsOf(List<(string Name, JsonNode Data)> events, string table)
    {
        var rows = new List<JsonNode?>();
        foreach (var (_, data) in events.Where(item => item.Name == "rows" && (string)item.Data["result"]! == table))
        {
            rows.RemoveRange((int)data["firstRow"]!, rows.Count - (int)data["firstRow"]!);
            rows.AddRange(data["rows"]!.AsArray());
        }
        return new JsonArray([.. rows.Select(row => row!.DeepClone())]);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        // Waits for the background work, which uses the database.
        await app.StopAsync(CancellationToken.None);
        await app.DisposeAsync();
        Directory.Delete(folder, recursive: true);
    }

    private async Task<string> WaitForImageAsync()
    {
        var images = Services.GetRequiredService<ImageStore>();
        ImageInfo? image = null;
        await WaitUntilAsync("the image describes itself", async () =>
        {
            image = (await images.ListAsync(Cancellation)).SingleOrDefault();
            return image is not null && image.Status != ImageStatus.Checking;
        });
        image!.Status.ShouldBe(ImageStatus.Ready, image.Message);
        return image.Id;
    }

    private static int FindFreePort()
    {
        using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
