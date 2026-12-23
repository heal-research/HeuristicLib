using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Server;
using static HEAL.HeuristicLib.Tests.Server.FakePlatform;

namespace HEAL.HeuristicLib.Tests.Server;

// Who can see and change what at the server.
public sealed class AccessScenarios
{
    // Ada is an administrator. Ben and Cem share a project, and Eva has another one.
    private static readonly string[] People =
    [
        "--Access:Mode=Token",
        "--Access:Tokens:0:Name=ada", "--Access:Tokens:0:Token=a", "--Access:Tokens:0:Administrator=true",
        "--Access:Tokens:1:Name=ben", "--Access:Tokens:1:Token=b", "--Access:Tokens:1:Projects:0=scheduling",
        "--Access:Tokens:2:Name=cem", "--Access:Tokens:2:Token=c", "--Access:Tokens:2:Projects:0=scheduling",
        "--Access:Tokens:3:Name=eva", "--Access:Tokens:3:Token=e", "--Access:Tokens:3:Projects:0=vision"
    ];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("", HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized)]
    [InlineData("wrong", HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized)]
    [InlineData("e", HttpStatusCode.NotFound, HttpStatusCode.NotFound)]
    [InlineData("c", HttpStatusCode.OK, HttpStatusCode.Forbidden)]
    [InlineData("b", HttpStatusCode.OK, HttpStatusCode.NoContent)]
    [InlineData("a", HttpStatusCode.OK, HttpStatusCode.NoContent)]
    public async Task MembersOfAProjectReadAndOwnersChange(string token, HttpStatusCode reading, HttpStatusCode changing)
    {
        await using var server = await FakePlatform.StartAsync(People);
        server.Http.UseToken("b");
        var batch = await server.Http.CreateAsync("/batches", new JsonObject { ["name"] = "Theirs", ["runs"] = new JsonArray(Request("scheduling")) });
        var run = $"/runs/{(await server.Http.GetAsync("/runs"))[0]!["id"]}";
        server.Http.UseToken(token);

        foreach (var path in new[] { run, $"{run}/history", $"{run}/results", $"{run}/results/best-quality", batch, $"{batch}/runs.csv" })
            (await GetStatusAsync(path)).ShouldBe(reading, path);
        if (reading != HttpStatusCode.Unauthorized)
        {
            var seen = reading == HttpStatusCode.OK ? 1 : 0;
            foreach (var path in new[] { "/runs", "/batches", $"/runs?batch={batch.Split('/')[^1]}", "/runs?project=scheduling" })
                (await server.Http.GetAsync(path)).AsArray().Count.ShouldBe(seen, path);
        }

        (await server.Http.PostAsync($"{batch}/cancel")).ShouldBe(changing);
        (await server.Http.PostAsync($"{batch}/restart")).ShouldBe(changing);
        (await server.Http.Client.DeleteAsync(run, Cancellation)).StatusCode.ShouldBe(changing);
        (await server.Http.Client.DeleteAsync(batch, Cancellation)).StatusCode.ShouldBe(changing);

        async Task<HttpStatusCode> GetStatusAsync(string path) => (await server.Http.Client.GetAsync(path, Cancellation)).StatusCode;
    }

    [Fact]
    public async Task OnlyAnAdministratorDecidesAboutImagesAndForeignProjects()
    {
        await using var server = await FakePlatform.StartAsync(People);
        foreach (var (token, approved, submitted) in new[] { ("b", HttpStatusCode.Forbidden, HttpStatusCode.BadRequest), ("a", HttpStatusCode.Accepted, HttpStatusCode.Created) })
        {
            server.Http.UseToken(token);
            (await server.Http.Client.PostAsJsonAsync("/images", new JsonObject { ["name"] = "x" }, Cancellation)).StatusCode.ShouldBe(approved);
            (await server.Http.Client.PostAsJsonAsync("/runs", Request("vision"), Cancellation)).StatusCode.ShouldBe(submitted);
        }
    }

    [Theory]
    [InlineData("--Access:Tokens:0:Name=ada")]
    [InlineData("--Access:Tokens:0:Token=a")]
    [InlineData("--Access:Tokens:0:Name=ada", "--Access:Tokens:0:Token=a", "--Access:Tokens:1:Name=ada", "--Access:Tokens:1:Token=b")]
    [InlineData("--Access:Tokens:0:Name=ada", "--Access:Tokens:0:Token=a", "--Access:Tokens:1:Name=ben", "--Access:Tokens:1:Token=a")]
    public async Task TheServerDoesNotStartWithAmbiguousTokens(params string[] settings)
    {
        (await Should.ThrowAsync<InvalidOperationException>(() => ServerApp.CreateAsync(["--Access:Mode=Token", .. settings]))).Message.ShouldContain("Access:Tokens");
    }

    [Fact]
    public void TheGroupsOfAProviderDecideAboutProjects()
    {
        var access = new AccessOptions { Mode = AccessMode.OpenIdConnect, OpenIdConnect = new OpenIdConnectOptions { AdministratorGroup = "operators" } };

        User(access, "/project-vision", "project-scheduling", "staff", "project-").ShouldBe(new UserInfo("ada", ["vision", "scheduling"], false));
        User(access, "/operators").ShouldBe(new UserInfo("ada", ["default"], true));
        User(access, "staff").ShouldBe(new UserInfo("ada", [], false));

        access.OpenIdConnect.DefaultProject = "guests";
        User(access, "staff").ShouldBe(new UserInfo("ada", ["guests"], false));

        // Nobody becomes an administrator by accident.
        access.OpenIdConnect.AdministratorGroup = null;
        User(access, "", "administrators").IsAdministrator.ShouldBeFalse();
    }

    [Fact]
    public async Task ClientsAndProgramsCanUseDifferentPorts()
    {
        await using var server = await RunningServer.StartOnPlatformAsync(null, "--Launcher:Kind=Process", "--Urls=http://127.0.0.1:0", "--Launcher:WorkerPort=1");

        // The test reaches the port for clients only.
        (await server.Client.GetAsync("/runs", Cancellation)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await server.PostAsync($"/worker/runs/{Guid.Empty}/attempts")).ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("cross-site", HttpStatusCode.Forbidden)]
    [InlineData("same-origin", HttpStatusCode.NotFound)]
    public async Task APageOfAnotherSiteCannotChangeRuns(string origin, HttpStatusCode expected)
    {
        await using var server = await FakePlatform.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/runs/{Guid.Empty}/cancel");
        request.Headers.Add("Sec-Fetch-Site", origin);

        (await server.Http.Client.SendAsync(request, Cancellation)).StatusCode.ShouldBe(expected);
    }

    private static UserInfo User(AccessOptions access, params string[] groups)
    {
        var identity = new ClaimsIdentity([new Claim("name", "ada"), .. groups.Select(group => new Claim("groups", group))], "test", "name", "role");
        return AccessSetup.GetUser(new ClaimsPrincipal(identity), access);
    }
}
