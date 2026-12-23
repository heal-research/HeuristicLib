using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Server;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace HEAL.HeuristicLib.Tests.Server;

// A clock that a test can move forward.
internal sealed class TestClock : TimeProvider
{
    private TimeSpan ahead;

    public void Advance(TimeSpan time) => ahead += time;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + ahead;
}

// Records what a server starts and removes, and sends the requests of the programs in their place.
internal sealed class FakePlatform : ILauncher, IAsyncDisposable
{
    private const string Image = "sha256:0123456789abcdef";

    private readonly Lock change = new();
    private readonly List<Launch> launches = [];
    private readonly Dictionary<string, LaunchedProgram> programs = [];
    private readonly List<string> removed = [];

    public RunningServer Http { get; private set; } = null!;

    public TestClock Clock { get; } = new();

    // Why the platform starts nothing at the moment.
    public string? Refusal { get; set; }

    // A program for whose removal the platform needs too much time.
    public string? Stuck { get; set; }

    // Everything that the server wanted to start, also what the platform refused.
    public IReadOnlyList<Launch> Launches
    {
        get
        {
            lock (change)
                return [.. launches];
        }
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // Starts a server that knows one image.
    public static async Task<FakePlatform> StartAsync(params string[] settings)
    {
        var platform = await StartWithUnknownImageAsync(settings);
        (await platform.DescribeAsync(await platform.LaunchedAsync(1))).ShouldBe(HttpStatusCode.NoContent);
        // The scenarios count only the programs of runs.
        await platform.RemovedAsync();
        lock (platform.change)
        {
            platform.launches.Clear();
            platform.removed.Clear();
        }
        return platform;
    }

    public static async Task<FakePlatform> StartWithUnknownImageAsync(params string[] settings)
    {
        var platform = new FakePlatform();
        platform.Http = await RunningServer.StartOnPlatformAsync(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<ILauncher>(platform));
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(platform.Clock));
        }, ["--Images:0=test", .. settings]);
        return platform;
    }

    public Task<Capacity> GetCapacityAsync(CancellationToken cancellationToken) => Task.FromResult(Capacity.Unlimited);

    public Task<ResolvedImage> ResolveAsync(string image, CancellationToken cancellationToken) => Task.FromResult(new ResolvedImage(Image, image));

    public Task StartAsync(Launch launch, CancellationToken cancellationToken)
    {
        lock (change)
        {
            launches.Add(launch);
            if (Refusal is not null)
                throw new InvalidOperationException(Refusal);
            programs[launch.Name] = new LaunchedProgram(launch.Name, ProgramState.Running);
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LaunchedProgram>> ListAsync(CancellationToken cancellationToken)
    {
        lock (change)
            return Task.FromResult<IReadOnlyList<LaunchedProgram>>([.. programs.Values]);
    }

    public Task RemoveAsync(string name, CancellationToken cancellationToken)
    {
        if (name == Stuck)
            throw new TaskCanceledException("The platform does not answer.");
        lock (change)
        {
            programs.Remove(name);
            removed.Add(name);
        }
        return Task.CompletedTask;
    }

    // Changes what the platform says about a program.
    public void Change(Launch launch, ProgramState state, string? message = null)
    {
        lock (change)
            programs[launch.Name] = new LaunchedProgram(launch.Name, state, message);
        Http.Services.GetRequiredService<DispatcherSignal>().Wake();
    }

    public Task<string> SubmitAsync(string project = "default", double? maximumSeconds = null)
    {
        return Http.SubmitAsync(Request(project, maximumSeconds));
    }

    public static JsonObject Request(string project = "default", double? maximumSeconds = null)
    {
        return new JsonObject
        {
            ["image"] = Image,
            ["problem"] = "test",
            ["project"] = project,
            ["resources"] = new JsonObject { ["maximumSeconds"] = maximumSeconds },
            ["configuration"] = new JsonObject { ["version"] = 1, ["root"] = new JsonObject { ["type"] = "Test" } }
        };
    }

    // Waits until the server has started a number of programs, and returns the last of them.
    public async Task<Launch> LaunchedAsync(int count)
    {
        await RunningServer.WaitUntilAsync($"the server has started {count} programs", async () =>
        {
            await CheckAsync();
            return Launches.Count >= count;
        });
        return Launches[count - 1];
    }

    // Names the programs of runs that the server has removed.
    public async Task<IReadOnlyList<string>> RemovedAsync()
    {
        await CheckAsync();
        lock (change)
            return [.. removed.Where(name => !name.StartsWith("hl-image-", StringComparison.Ordinal)).Distinct()];
    }

    // Lets the server compare its runs with the platform once.
    public Task CheckAsync() => Http.Services.GetServices<IHostedService>().OfType<Dispatcher>().Single().CheckAsync(Cancellation);

    // Begins to work on the run of a program. Returns the number of the attempt, or null when the server does not need the program.
    public async Task<int?> BeginAsync(Launch launch, string? key = null)
    {
        using var response = await SendAsync(HttpMethod.Post, launch, "attempts", new JsonObject { ["key"] = key ?? Guid.NewGuid().ToString() });
        if (response.StatusCode == HttpStatusCode.Gone)
            return null;
        return (int)(await response.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!["attempt"]!;
    }

    public async Task<HttpStatusCode> SendAsync(Launch launch, int attempt, int sequence, params JsonNode[] messages)
    {
        using var response = await SendAsync(HttpMethod.Post, launch, $"attempts/{attempt}/messages",
            new JsonObject { ["sequence"] = sequence, ["messages"] = new JsonArray([.. messages.Select(message => message.DeepClone())]) });
        return response.StatusCode;
    }

    // Answers for the program of the image.
    public async Task<HttpStatusCode> DescribeAsync(Launch launch)
    {
        using var response = await SendAsync(HttpMethod.Put, launch, "description", JsonNode.Parse("""
            {"version":1,"components":[],"problems":[{"id":"test","candidate":"RealVector","objectives":["minimize"],"configurationSchema":{},
              "tables":[{"name":"best-quality","columns":[{"name":"evaluations","type":"integer"},{"name":"quality","type":"real"}]}]}]}
            """)!);
        return response.StatusCode;
    }

    public static JsonObject Rows(int evaluations, double quality)
    {
        return new JsonObject { ["event"] = "rows", ["result"] = "best-quality", ["rows"] = new JsonArray(new JsonArray(evaluations, quality)) };
    }

    public static JsonObject End(string outcome) => new() { ["event"] = "end", ["outcome"] = outcome };

    public async Task<string> RowsAsync(string run) => (await Http.GetAsync($"{run}/results/best-quality"))["rows"]!.ToJsonString();

    public ValueTask DisposeAsync() => Http.DisposeAsync();

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, Launch launch, string path, JsonNode body)
    {
        // The address names the public host of the server, which the test does not use.
        using var request = new HttpRequestMessage(method, $"{new Uri(launch.Address).AbsolutePath}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", launch.Token);
        request.Content = JsonContent.Create(body);
        return await Http.Client.SendAsync(request, Cancellation);
    }
}
