using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Server;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static HEAL.HeuristicLib.Tests.Server.FakePlatform;

namespace HEAL.HeuristicLib.Tests.Server;

// What clients send to the server, and what they get back.
public sealed class RequestScenarios
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("image", "\"unknown\"", "is not approved")]
    [InlineData("problem", "\"unknown\"", "offers no problem")]
    [InlineData("data", "{}", "takes no data")]
    [InlineData("project", "\" \"", "name of the project is empty")]
    [InlineData("priority", "99", "priority")]
    [InlineData("prioritty", "\"high\"", "prioritty")]
    [InlineData("resources", """{"cores":0.001}""", "at least 0.1 cores")]
    [InlineData("resources", """{"cores":17}""", "at most 16 cores")]
    [InlineData("resources", """{"memoryMegabytes":0}""", "must be positive")]
    [InlineData("resources", """{"maximumSeconds":1e9}""", "at most")]
    [InlineData("labels", """{" ":"a"}""", "needs a name")]
    [InlineData("labels", """{"a":null}""", "has no text")]
    [InlineData("configuration", """{"version":1}""", "$.root")]
    [InlineData("configuration", "null", "malformed")]
    public async Task AMistakeInARequestIsNamed(string field, string value, string reason)
    {
        await using var server = await FakePlatform.StartAsync();
        var request = Request();
        request[field] = JsonNode.Parse(value);

        using var response = await server.Http.Client.PostAsJsonAsync("/runs", request, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ((string)(await response.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!["detail"]!).ShouldContain(reason);
        (await server.Http.GetAsync("/runs")).AsArray().ShouldBeEmpty();
    }

    [Fact]
    public async Task AConfigurationHasALimitedLength()
    {
        await using var server = await FakePlatform.StartAsync();
        var request = Request();
        request["configuration"]!["root"]!["parameters"] = new JsonObject { ["Values"] = new JsonArray([.. Enumerable.Repeat(0, 60_000).Select(value => JsonValue.Create(value))]) };

        using var response = await server.Http.Client.PostAsJsonAsync("/runs", request, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("/runs?status=unknown")]
    [InlineData("/runs?status=3")]
    [InlineData("/runs?limit=0")]
    [InlineData("/runs?limit=1001")]
    [InlineData("/batches?limit=-1")]
    public async Task AMistakeInAQueryIsNotIgnored(string query)
    {
        await using var server = await FakePlatform.StartAsync();

        (await server.Http.Client.GetAsync(query, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AListContinuesAfterItsLastEntry()
    {
        await using var server = await FakePlatform.StartAsync();
        for (var i = 0; i < 5; i++)
            await server.SubmitAsync();

        var first = (await server.Http.GetAsync("/runs?limit=3")).AsArray();
        var second = (await server.Http.GetAsync($"/runs?limit=3&before={first[^1]!["id"]}")).AsArray();

        first.Count.ShouldBe(3);
        second.Count.ShouldBe(2);
        first.Concat(second).Select(run => (string)run!["id"]!).Distinct().Count().ShouldBe(5);
    }

    [Fact]
    public async Task ABatchCanBeCanceledRestartedAndDeletedAsAWhole()
    {
        await using var server = await FakePlatform.StartAsync("--Launcher:Cores=1");
        var batch = await server.Http.CreateAsync("/batches", new JsonObject { ["name"] = "Three", ["runs"] = new JsonArray(Request(), Request(), Request()) });
        var program = await server.LaunchedAsync(1);
        await server.BeginAsync(program);
        await server.SendAsync(program, 1, 1, Rows(1, 9), End("completed"));
        await server.LaunchedAsync(2);

        (await server.Http.PostAsync($"{batch}/cancel")).ShouldBe(HttpStatusCode.NoContent);
        (await CountsAsync()).ShouldBe((0, 1, 2));
        await server.CheckAsync();
        server.Launches.Count.ShouldBe(2);

        // The completed run keeps its results.
        (await server.Http.PostAsync($"{batch}/restart")).ShouldBe(HttpStatusCode.NoContent);
        (await CountsAsync()).ShouldBe((2, 1, 0));
        await server.LaunchedAsync(3);

        (await server.Http.Client.DeleteAsync(batch, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await server.Http.GetAsync("/runs")).AsArray().ShouldBeEmpty();
        (await server.RemovedAsync()).ShouldBe(server.Launches.Select(launch => launch.Name), ignoreOrder: true);

        async Task<(int Queued, int Completed, int Canceled)> CountsAsync()
        {
            var runs = (await server.Http.GetAsync(batch))["runs"]!;
            return ((int)runs["queued"]!, (int)runs["completed"]!, (int)runs["canceled"]!);
        }
    }

    [Fact]
    public async Task ATableForExcelContainsNoFormulas()
    {
        await using var server = await FakePlatform.StartAsync();
        var request = Request();
        request["labels"] = new JsonObject { ["seed"] = "=1+1", ["step"] = "-0.5", ["text"] = "a,\"b\"" };
        var batch = await server.Http.CreateAsync("/batches", new JsonObject { ["name"] = "Labels", ["runs"] = new JsonArray(request) });

        var table = (await server.Http.Client.GetStringAsync($"{batch}/runs.csv", Cancellation)).Split("\r\n");

        // A label cannot take the place of a column of the server.
        table[0].ShouldBe("run,problem,status,seed,attempt,seconds,label.seed,step,text");
        table[1].ShouldEndWith(",'=1+1,-0.5,\"a,\"\"b\"\"\"");
    }

    [Fact]
    public async Task ABatchNamesTheRunThatIsWrong()
    {
        await using var server = await FakePlatform.StartAsync();

        (await RefuseAsync(Request(), null)).ShouldContain("null");
        (await RefuseAsync(Request(), Request("other"), Request(maximumSeconds: 0))).ShouldContain("Run 3");
        (await RefuseAsync(Request(), Request("other"))).ShouldContain("one project");

        async Task<string> RefuseAsync(params JsonNode?[] runs)
        {
            using var response = await server.Http.Client.PostAsJsonAsync("/batches", new JsonObject { ["name"] = "Wrong", ["runs"] = new JsonArray(runs) }, Cancellation);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            return (string)(await response.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!["detail"]!;
        }
    }

    [Fact]
    public async Task ARestartCountsLikeANewRun()
    {
        await using var server = await FakePlatform.StartAsync("--Limits:OpenRuns=2");
        var batch = await server.Http.CreateAsync("/batches", new JsonObject { ["name"] = "Two", ["runs"] = new JsonArray(Request(), Request()) });
        var run = $"/runs/{(await server.Http.GetAsync("/runs"))[0]!["id"]}";
        await server.Http.PostAsync($"{batch}/cancel");
        await server.SubmitAsync();

        (await server.Http.PostAsync($"{batch}/restart")).ShouldBe(HttpStatusCode.TooManyRequests);
        (await server.Http.PostAsync($"{run}/restart")).ShouldBe(HttpStatusCode.Accepted);
        (await server.Http.PostAsync($"{run}/cancel")).ShouldBe(HttpStatusCode.Accepted);
        await server.SubmitAsync();
        (await server.Http.PostAsync($"{run}/restart")).ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task ABatchWithoutRunsIsStillReadable()
    {
        await using var server = await FakePlatform.StartAsync();
        var batch = await server.Http.CreateAsync("/batches", new JsonObject { ["name"] = "One", ["runs"] = new JsonArray(Request()) });
        await server.Http.Client.DeleteAsync($"/runs/{(await server.Http.GetAsync("/runs"))[0]!["id"]}", Cancellation);

        (await server.Http.Client.GetStringAsync($"{batch}/runs.csv", Cancellation)).ShouldStartWith("run,problem,status");
    }

    [Fact]
    public async Task ANewRunOfAWithdrawnImageIsRefusedAndAWaitingOneFails()
    {
        await using var server = await FakePlatform.StartAsync("--Launcher:Cores=1");
        await server.SubmitAsync();
        var program = await server.LaunchedAsync(1);
        await server.BeginAsync(program);
        var waiting = await server.SubmitAsync();

        var image = (string)(await server.Http.GetAsync("/images"))[0]!["id"]!;
        (await server.Http.Client.DeleteAsync($"/images/{image}", Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await server.Http.Client.PostAsJsonAsync("/runs", Request(), Cancellation)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        // The run that already executes continues.
        (await server.SendAsync(program, 1, 1, Rows(1, 9), End("completed"))).ShouldBe(HttpStatusCode.NoContent);
        ((string)(await server.Http.WaitForEndAsync(waiting))["message"]!).ShouldContain("not approved");
    }

    [Fact]
    public async Task ARestartOfTheServerDoesNotApproveAWithdrawnImage()
    {
        await using var server = await FakePlatform.StartAsync();
        var image = (string)(await server.Http.GetAsync("/images"))[0]!["id"]!;
        await server.Http.Client.DeleteAsync($"/images/{image}", Cancellation);

        // The part of the server that approves the images from the settings.
        var start = ActivatorUtilities.CreateInstance<ConfiguredImages>(server.Http.Services);
        await start.StartAsync(Cancellation);
        await start.ExecuteTask!;

        (await server.Http.GetAsync("/images")).AsArray().ShouldBeEmpty();
        using var response = await server.Http.Client.PostAsJsonAsync("/images", new JsonObject { ["name"] = "test" }, Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await server.Http.GetAsync("/images")).AsArray().Count.ShouldBe(1);
    }

    [Fact]
    public async Task TheServerForgetsOldRunsAndTheirDocuments()
    {
        await using var server = await FakePlatform.StartAsync("--Limits:KeepDays=30");
        var run = await server.SubmitAsync();
        await server.Http.PostAsync($"{run}/cancel");
        var cleanup = server.Http.Services.GetServices<IHostedService>().OfType<Cleanup>().Single();
        var now = server.Clock.GetUtcNow().UtcDateTime;

        await cleanup.CleanAsync(now.AddDays(29), Cancellation);
        (await server.Http.GetAsync(run))["configuration"].ShouldNotBeNull();

        await cleanup.CleanAsync(now.AddDays(31), Cancellation);
        (await server.Http.Client.GetAsync(run, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await using var database = await server.Http.Services.GetRequiredService<IDbContextFactory<RunDatabase>>().CreateDbContextAsync(Cancellation);
        (await database.Documents.CountAsync(Cancellation)).ShouldBe(0);
    }

    [Fact]
    public async Task TheServerRefusesTheTablesOfAnotherVersion()
    {
        await using var server = await FakePlatform.StartAsync();
        var databases = server.Http.Services.GetRequiredService<IDbContextFactory<RunDatabase>>();
        // A second replica of the same version shares the database.
        (await databases.PrepareAsync(Cancellation)).ShouldBe(server.Http.Services.GetRequiredService<ServerIdentity>().Name);

        await using var database = await databases.CreateDbContextAsync(Cancellation);
        await database.Identities.ExecuteUpdateAsync(set => set.SetProperty(identity => identity.Tables, "others"), Cancellation);

        (await Should.ThrowAsync<InvalidOperationException>(() => databases.PrepareAsync(Cancellation))).Message.ShouldContain("another version");
    }
}
