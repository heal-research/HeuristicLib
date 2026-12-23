using System.Security.Authentication;
using Microsoft.Extensions.Caching.Memory;
using OrasProject.Oras.Exceptions;
using OrasProject.Oras.Registry;
using OrasProject.Oras.Registry.Remote;
using OrasProject.Oras.Registry.Remote.Auth;
using OrasProject.Oras.Registry.Remote.Exceptions;

namespace HEAL.HeuristicLib.Server;

/// <summary>Finds images in registries that implement the OCI distribution API, such as those of GitHub, GitLab, Docker Hub or Harbor.</summary>
public sealed class ImageRegistries(ServerOptions options, IHttpClientFactory clients) : ICredentialProvider, IRealmValidator, IDisposable
{
    private const string DockerHub = "docker.io";
    // Where Docker Hub has its images.
    private const string DockerHubServer = "registry-1.docker.io";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly MemoryCache tokens = new(new MemoryCacheOptions());

    /// <summary>Checks the form of an image name.</summary>
    /// <exception cref="InvalidOperationException">The text is not the name of an image.</exception>
    public static void Check(string image) => Parse(image);

    /// <summary>Tells whether an image name starts with a registry. One without a registry means Docker Hub, or an image on the computer.</summary>
    public static bool NamesRegistry(string image)
    {
        // The rule of Docker.
        var parts = image.Split('/');
        return parts.Length > 1 && (parts[0].Contains('.') || parts[0].Contains(':') || parts[0] == "localhost");
    }

    /// <summary>Finds the digest behind the tag of an image.</summary>
    /// <exception cref="InvalidOperationException">The image does not exist or is not accessible.</exception>
    public async Task<ResolvedImage> ResolveAsync(string image, CancellationToken cancellationToken)
    {
        var reference = Parse(image);
        if (reference.ContentReference is null)
            throw new InvalidOperationException($"'{image}' names no tag. Add one, such as ':1.0'.");

        var client = clients.CreateClient();
        client.Timeout = Patience;
        var repository = new Repository(new RepositoryOptions
        {
            Reference = reference,
            Client = new Client(client, this, new Cache(tokens)) { RealmValidator = this },
            PlainHttp = Find(reference.Registry)?.Http ?? false
        });
        try
        {
            var descriptor = await repository.ResolveAsync(reference.ContentReference, cancellationToken);
            return new ResolvedImage(descriptor.Digest, $"{reference.Registry}/{reference.Repository}@{descriptor.Digest}");
        }
        catch (Exception exception) when (exception is NotFoundException or ResponseException or HttpRequestException or AuthenticationException)
        {
            throw new InvalidOperationException($"The registry does not provide the image '{image}': {exception.Message}", exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException($"The registry of the image '{image}' did not answer within {Patience.TotalSeconds} seconds.", exception);
        }
    }

    /// <summary>Finds the settings of the registry that an image name starts with.</summary>
    public RegistryOptions? FindFor(string image) => Find(Complete(image).Split('/')[0]);

    public Task<Credential> ResolveCredentialAsync(string hostname, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Find(hostname) is RegistryOptions { Username: not null } registry
            ? new Credential(registry.Username, registry.Password)
            : new Credential());
    }

    /// <summary>Accepts the server that a registry names for its tokens.</summary>
    /// <remarks>
    /// Docker does the same, because this server often has another name, as at GitLab and Docker Hub. It only learns the credentials
    /// for the registry that named it.
    /// </remarks>
    public Task<bool> IsRealmAllowedAsync(Uri registryUri, Uri realmUri, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(realmUri.Scheme == Uri.UriSchemeHttps || (realmUri.Scheme == Uri.UriSchemeHttp && Find(registryUri.Authority) is RegistryOptions { Http: true }));
    }

    public void Dispose() => tokens.Dispose();

    private static Reference Parse(string image)
    {
        return Reference.TryParse(Complete(image), out var reference) ? reference : throw new InvalidOperationException($"'{image}' is not the name of an image.");
    }

    private static string Complete(string image)
    {
        if (NamesRegistry(image))
            return image;
        return image.Contains('/') ? $"{DockerHub}/{image}" : $"{DockerHub}/library/{image}";
    }

    private RegistryOptions? Find(string host)
    {
        var name = host == DockerHubServer ? DockerHub : host;
        return options.Registries.Find(registry => string.Equals(registry.Host, name, StringComparison.OrdinalIgnoreCase));
    }
}
