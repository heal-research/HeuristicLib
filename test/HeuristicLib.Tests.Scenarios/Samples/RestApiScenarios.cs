using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Samples.RestApi;
using Microsoft.AspNetCore.Builder;

namespace HEAL.HeuristicLib.Tests.Scenarios.Samples;

public sealed class RestApiScenarios
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AClientCompletesADraftAndFollowsItsRunToTheResult()
    {
        await using var server = await Server.StartAsync();
        var draft = Search(generations: 50);
        draft["root"]!["parameters"]!.AsObject().Remove("Mutator");

        var offers = await server.PostAsync("/configurations/compatible", new JsonObject { ["configuration"] = draft.DeepClone(), ["path"] = "Mutator" });
        offers["matches"]!.AsArray().Where(match => (string)match!["compatibility"]! == "compatible").Select(match => (string)match!["id"]!)
            .ShouldBe(["RealVector.GaussianMutator"]);
        var report = await server.PostAsync("/configurations/check", draft);
        report["diagnostics"]!.AsArray().Select(diagnostic => (string)diagnostic!["path"]!).ShouldBe(["root.Mutator"]);

        var run = await server.SubmitAsync(Search(generations: 50));
        var events = await server.FollowAsync(run, cancellationToken: Cancellation).ToListAsync(Cancellation);

        Status(events[^1]).ShouldBe("completed");
        var population = Rows(events, "population-quality");
        population.Count.ShouldBe(50);
        population.Select(row => (long)row[0]!).ShouldBeInOrder();
        var best = Rows(events, "best-quality");
        best.Select(row => (double)row[1]!).ShouldBeInOrder(SortDirection.Descending);

        // The streamed rows and the stored table agree, and the solution has the quality of the last row.
        var table = await server.GetAsync($"{run}/results/best-quality");
        table["rows"]!.ToJsonString().ShouldBe(new JsonArray([.. best.Select(row => row.DeepClone())]).ToJsonString());
        var solution = await server.GetAsync($"{run}/results/best-solution");
        ((double)solution["quality"]![0]!).ShouldBe((double)best[^1][1]!);
        solution["value"]!.AsArray().Sum(value => (double)value! * (double)value!).ShouldBe((double)best[^1][1]!, 1e-12);
    }

    [Fact]
    public async Task PausingARunDoesNotChangeItsResult()
    {
        await using var server = await Server.StartAsync();
        var uninterrupted = await server.SubmitAsync(Search(generations: 3000));
        var interrupted = await server.SubmitAsync(Search(generations: 3000));

        (await server.ControlAsync(interrupted, "pause")).ShouldBe(HttpStatusCode.Accepted);
        await server.WaitForAsync(interrupted, "paused");
        (await server.ControlAsync(interrupted, "resume")).ShouldBe(HttpStatusCode.Accepted);
        await server.WaitForAsync(interrupted, "completed");
        await server.WaitForAsync(uninterrupted, "completed");

        (await server.GetAsync($"{interrupted}/results")).ToJsonString().ShouldBe((await server.GetAsync($"{uninterrupted}/results")).ToJsonString());
    }

    [Fact]
    public async Task AResumeRightAfterAPauseIsNotLost()
    {
        await using var server = await Server.StartAsync();
        var run = await server.SubmitAsync(Search(generations: null));

        for (var i = 0; i < 200; i++)
        {
            (await server.ControlAsync(run, "pause")).ShouldBe(HttpStatusCode.Accepted);
            (await server.ControlAsync(run, "resume")).ShouldBe(HttpStatusCode.Accepted);
        }

        await server.WaitForAsync(run, "running");
        var evaluations = await LastEvaluationsAsync();
        await server.FollowAsync(run, cancellationToken: Cancellation).TakeUntilAsync(Cancellation, events =>
            Rows(events, "population-quality") is [.., var last] && (long)last[0]! > evaluations);

        async Task<long> LastEvaluationsAsync()
        {
            var table = await server.GetAsync($"{run}/results/population-quality");
            return table["rows"]!.AsArray() is [.., var last] ? (long)last![0]! : 0;
        }
    }

    [Fact]
    public async Task AReconnectingClientContinuesAfterTheLastEventItReceived()
    {
        await using var server = await Server.StartAsync();
        var run = await server.SubmitAsync(Search(generations: null));

        // Leaves after rows of both tables, while the run continues without a client.
        var received = await server.FollowAsync(run, cancellationToken: Cancellation).TakeUntilAsync(Cancellation, events => events.Count(item => item.EventType == "rows") == 4);
        await server.ControlAsync(run, "cancel");
        received.AddRange(await server.FollowAsync(run, received[^1].EventId, Cancellation).ToListAsync(Cancellation));

        Status(received[^1]).ShouldBe("canceled");
        foreach (var name in new[] { "best-quality", "population-quality" })
        {
            var stored = await server.GetAsync($"{run}/results/{name}");
            Rows(received, name).Select(row => row.ToJsonString()).ShouldBe(stored["rows"]!.AsArray().Select(row => row!.ToJsonString()));
        }

        // A browser reconnects after the end of a stream until it gets this answer.
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{run}/events");
        request.Headers.Add("Last-Event-ID", received[^1].EventId);
        (await server.Client.SendAsync(request, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ARunWaitsForASlotAndAPausedRunFreesItsOwn()
    {
        await using var server = await Server.StartAsync(new RunLimits { ParallelRuns = 1 });
        var first = await server.SubmitAsync(Search(generations: null));
        await server.WaitForAsync(first, "running");
        var second = await server.SubmitAsync(Search(generations: 5));
        ((string)(await server.GetAsync(second))["status"]!).ShouldBe("queued");

        await server.ControlAsync(first, "pause");

        await server.WaitForAsync(second, "completed");
        ((string)(await server.GetAsync(first))["status"]!).ShouldBe("paused");
        await server.ControlAsync(first, "cancel");
        ((string)(await server.GetAsync(first))["status"]!).ShouldBe("canceled");
        // A canceled run keeps its results and cannot continue.
        (await server.GetAsync($"{first}/results/best-quality"))["rows"]!.AsArray().ShouldNotBeEmpty();
        (await server.ControlAsync(first, "resume")).ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task TheHostEndsARunThatReachesItsTimeLimit()
    {
        await using var server = await Server.StartAsync(new RunLimits { ExecutionTime = TimeSpan.FromMilliseconds(200) });

        var run = await server.SubmitAsync(Search(generations: null));

        await server.WaitForAsync(run, "canceled");
        ((string)(await server.GetAsync(run))["message"]!).ShouldContain("limit");
    }

    [Fact]
    public async Task TheHostReplacesFinishedRunsButNoUnfinishedOnes()
    {
        await using var server = await Server.StartAsync(new RunLimits { StoredRuns = 1 });
        var endless = await server.SubmitAsync(Search(generations: null));

        (await server.Client.PostAsJsonAsync("/runs", Request(Search(generations: 5)), Cancellation)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        await server.ControlAsync(endless, "cancel");
        await server.WaitForAsync(endless, "canceled");
        await server.SubmitAsync(Search(generations: 5));

        (await server.Client.GetAsync(endless, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ADeletedRunIsGone()
    {
        await using var server = await Server.StartAsync();
        var run = await server.SubmitAsync(Search(generations: null));

        (await server.Client.DeleteAsync(run, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await server.Client.GetAsync(run, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ARunIsRejectedWithTheReportOfItsConfiguration()
    {
        await using var server = await Server.StartAsync();
        var missing = Search(generations: 5);
        missing["root"]!["parameters"]!["Mutator"]!["parameters"]!.AsObject().Remove("Positions");
        // Building succeeds, and the check against the problem rejects the size.
        var empty = Search(generations: 5);
        empty["root"]!["parameters"]!["PopulationSize"] = 0;

        (await RejectAsync(missing)).ShouldBe(("missing-input", "root.Mutator.Positions"));
        (await RejectAsync(empty)).ShouldBe(("invalid-setting", "PopulationSize"));

        async Task<(string, string)> RejectAsync(JsonObject configuration)
        {
            var response = await server.Client.PostAsJsonAsync("/runs", Request(configuration), Cancellation);
            response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            var diagnostic = (await response.Content.ReadFromJsonAsync<JsonObject>(Cancellation))!["diagnostics"]!.AsArray().ShouldHaveSingleItem()!;
            return ((string)diagnostic["code"]!, (string)diagnostic["path"]!);
        }
    }

    [Theory]
    [InlineData("no problem", """{"configuration":{"version":1,"root":{"type":"GeneticAlgorithm"}}}""")]
    [InlineData("unknown problem", """{"problem":"none","configuration":{"version":1,"root":{"type":"GeneticAlgorithm"}}}""")]
    [InlineData("definition without a type", """{"problem":"sphere","configuration":{"version":1,"root":{}}}""")]
    [InlineData("no JSON", "{")]
    public async Task AMalformedRequestIsABadRequestWithAReason(string defect, string body)
    {
        await using var server = await Server.StartAsync();

        var response = await server.Client.PostAsync("/runs", new StringContent(body, Encoding.UTF8, "application/json"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, defect);
        ((string?)(await response.Content.ReadFromJsonAsync<JsonObject>(Cancellation))!["detail"]).ShouldNotBeNullOrWhiteSpace(defect);
    }

    // Without a generation limit, the search runs until the host or a client ends it.
    private static JsonObject Search(int? generations)
    {
        return JsonNode.Parse($$$"""
            {"version":1,"root":{"type":"GeneticAlgorithm","parameters":{
              "Creator":{"type":"RealVector.UniformDistributedCreator"},
              "Crossover":{"type":"RealVector.DiscreteCrossover"},
              "Mutator":{"type":"RealVector.GaussianMutator","parameters":{"Positions":1,"MutationStrength":0.1}},
              "MaximumGenerations":{{{generations?.ToString() ?? "null"}}}
            } } }
            """)!.AsObject();
    }

    private static JsonObject Request(JsonObject configuration)
    {
        return new JsonObject { ["problem"] = "sphere", ["configuration"] = configuration.DeepClone(), ["seed"] = 42 };
    }

    private static string Status(SseItem<JsonObject> item)
    {
        item.EventType.ShouldBe("status");
        return (string)item.Data["status"]!;
    }

    // Also checks that each event continues where the previous one of the same table ended.
    private static List<JsonNode> Rows(IEnumerable<SseItem<JsonObject>> events, string table)
    {
        var rows = new List<JsonNode>();
        foreach (var data in events.Where(item => item.EventType == "rows").Select(item => item.Data).Where(data => (string)data["result"]! == table))
        {
            ((int)data["firstRow"]!).ShouldBe(rows.Count);
            rows.AddRange(data["rows"]!.AsArray().Select(row => row!));
        }
        return rows;
    }

    private sealed class Server(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client => client;

        public static async Task<Server> StartAsync(RunLimits? limits = null)
        {
            var app = SearchApi.Create(port: 0, limits ?? new RunLimits());
            await app.StartAsync(Cancellation);
            return new Server(app, new HttpClient { BaseAddress = new Uri(app.Urls.Single()) });
        }

        public async Task<JsonNode> GetAsync(string path) => (await client.GetFromJsonAsync<JsonNode>(path, Cancellation))!;

        public async Task<JsonNode> PostAsync(string path, JsonNode body)
        {
            var response = await client.PostAsJsonAsync(path, body, Cancellation);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!;
        }

        public async Task<string> SubmitAsync(JsonObject configuration)
        {
            var response = await client.PostAsJsonAsync("/runs", Request(configuration), Cancellation);
            response.StatusCode.ShouldBe(HttpStatusCode.Created);
            return response.Headers.Location!.ToString();
        }

        public async Task<HttpStatusCode> ControlAsync(string run, string action)
        {
            return (await client.PostAsync($"{run}/{action}", null, Cancellation)).StatusCode;
        }

        public async Task WaitForAsync(string run, string status)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            while ((string)(await GetAsync(run))["status"]! != status)
                await Task.Delay(10, timeout.Token);
        }

        public async IAsyncEnumerable<SseItem<JsonObject>> FollowAsync(string run, string? lastEventId = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{run}/events");
            if (lastEventId is not null)
                request.Headers.Add("Last-Event-ID", lastEventId);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var parser = SseParser.Create(stream, (_, data) => JsonNode.Parse(data)!.AsObject());
            await foreach (var item in parser.EnumerateAsync(cancellationToken))
                yield return item;
        }

        public async ValueTask DisposeAsync()
        {
            client.Dispose();
            await app.DisposeAsync();
        }
    }
}

file static class AsyncEnumerableExtensions
{
    public static async Task<List<T>> TakeUntilAsync<T>(this IAsyncEnumerable<T> source, CancellationToken cancellationToken, Func<List<T>, bool> enough)
    {
        var items = new List<T>();
        await foreach (var item in source.WithCancellation(cancellationToken))
        {
            items.Add(item);
            if (enough(items))
                break;
        }
        return items;
    }
}
