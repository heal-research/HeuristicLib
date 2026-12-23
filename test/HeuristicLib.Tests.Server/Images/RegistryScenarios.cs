using System.Net;
using System.Text;
using HEAL.HeuristicLib.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HEAL.HeuristicLib.Tests.Server;

// The server asks registries which image a name means. A small registry of the test hands out tokens, as those of GitHub and GitLab do.
public sealed class RegistryScenarios
{
    private const string Digest = "sha256:9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ATagBecomesTheDigestThatItMeansAtTheMoment()
    {
        await using var registry = await StartRegistryAsync();
        var host = new Uri(registry.Urls.First()).Authority;
        using var registries = Create(new RegistryOptions { Host = host, Http = true, Username = "robot", Password = "secret" });

        var image = await registries.ResolveAsync($"{host}/group/project/worker:1.0", Cancellation);

        image.ShouldBe(new ResolvedImage(Digest, $"{host}/group/project/worker@{Digest}"));
    }

    [Fact]
    public async Task AnImageThatTheRegistryDoesNotProvideIsAMistakeOfTheClient()
    {
        await using var registry = await StartRegistryAsync();
        var host = new Uri(registry.Urls.First()).Authority;
        using var registries = Create(new RegistryOptions { Host = host, Http = true, Username = "robot", Password = "secret" });
        using var strangers = Create(new RegistryOptions { Host = host, Http = true });

        await ShouldFailAsync(registries, $"{host}/group/project/worker:2.0", "does not provide the image");
        await ShouldFailAsync(strangers, $"{host}/group/project/worker:1.0", "does not provide the image");
        await ShouldFailAsync(registries, $"{host}/group/project/worker", "names no tag");
        await ShouldFailAsync(registries, $"{host}/Not A Name:1.0", "is not the name of an image");
        await ShouldFailAsync(registries, "", "is not the name of an image");
    }

    [Fact]
    public async Task TheCredentialsForDockerHubReachItsServer()
    {
        using var registries = Create(new RegistryOptions { Host = "docker.io", Username = "robot", Password = "secret" });

        (await registries.ResolveCredentialAsync("registry-1.docker.io", Cancellation)).Username.ShouldBe("robot");
        (await registries.ResolveCredentialAsync("ghcr.io", Cancellation)).Username.ShouldBeNull();
        registries.FindFor("library/alpine:3")!.Username.ShouldBe("robot");
    }

    [Theory]
    [InlineData("worker", false)]
    [InlineData("group/worker:1.0", false)]
    [InlineData("ghcr.io/group/worker:1.0", true)]
    [InlineData("localhost/worker", true)]
    [InlineData("registry:5000/worker", true)]
    public void AFirstPartThatLooksLikeAHostNamesARegistry(string image, bool expected)
    {
        ImageRegistries.NamesRegistry(image).ShouldBe(expected);
    }

    private static async Task ShouldFailAsync(ImageRegistries registries, string image, string reason)
    {
        (await Should.ThrowAsync<InvalidOperationException>(() => registries.ResolveAsync(image, Cancellation))).Message.ShouldContain(reason);
    }

    private static ImageRegistries Create(RegistryOptions registry)
    {
        var clients = new ServiceCollection().AddHttpClient().BuildServiceProvider().GetRequiredService<IHttpClientFactory>();
        return new ImageRegistries(new ServerOptions { Registries = [registry] }, clients);
    }

    private static async Task<WebApplication> StartRegistryAsync()
    {
        const string Token = "short-lived";
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var registry = builder.Build();
        registry.MapGet("/token", (HttpRequest request) =>
        {
            var expected = $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes("robot:secret"))}";
            return request.Headers.Authorization == expected ? Results.Json(new { token = Token }) : Results.Unauthorized();
        });
        registry.MapMethods("/v2/group/project/worker/manifests/{tag}", ["HEAD", "GET"], (string tag, HttpContext context) =>
        {
            if (context.Request.Headers.Authorization != $"Bearer {Token}")
            {
                context.Response.Headers.WWWAuthenticate =
                    $"Bearer realm=\"http://{context.Request.Host}/token\",server=\"registry\",scope=\"repository:group/project/worker:pull\"";
                return Results.StatusCode((int)HttpStatusCode.Unauthorized);
            }
            if (tag != "1.0")
                return Results.NotFound();
            context.Response.Headers["Docker-Content-Digest"] = Digest;
            context.Response.ContentType = "application/vnd.oci.image.index.v1+json";
            context.Response.ContentLength = 2;
            return Results.Empty;
        });
        await registry.StartAsync(Cancellation);
        return registry;
    }
}
