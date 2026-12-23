using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using Docker.DotNet;
using Docker.DotNet.Models;
using HEAL.HeuristicLib.Worker;

namespace HEAL.HeuristicLib.Server;

/// <summary>Starts programs as containers of a Docker engine.</summary>
/// <remarks>
/// A container cannot write files, has no privileges and reaches only the network from the settings. This contains the mistakes of
/// a known author. It is not enough for images from strangers.
/// </remarks>
public sealed class DockerLauncher(ServerOptions options, ServerIdentity identity, ImageRegistries registries) : ILauncher, IDisposable
{
    private const string ServerLabel = "heuristiclib.server";
    private const string User = "1654:1654";
    // How a container ends that somebody kills, that a stopping engine ends, and that a crashed engine leaves behind.
    private static readonly int[] InterruptedExitCodes = [137, 143, 255];
    private const long ProcessLimit = 256;

    // How long a container can exist before it starts. The server starts it immediately, unless it stops in between.
    private static readonly TimeSpan StartTime = TimeSpan.FromSeconds(30);

    private readonly IDockerClient docker = new DockerClientBuilder().Build();
    // The images that the engine loads again, because somebody deleted them.
    private readonly ConcurrentDictionary<string, Task> missingImages = new();
    private Capacity? capacity;

    public async Task<Capacity> GetCapacityAsync(CancellationToken cancellationToken)
    {
        if (capacity is null)
        {
            // Those of the engine, which can be on another computer or have a part of this one.
            var engine = await docker.System.GetSystemInfoAsync(cancellationToken);
            capacity = Capacity.OfComputer(engine.NCPU, engine.MemTotal);
        }
        return capacity;
    }

    public async Task<ResolvedImage> ResolveAsync(string image, CancellationToken cancellationToken)
    {
        ImageRegistries.Check(image);
        try
        {
            // A name without a registry can mean an image that was built on this computer, which no registry knows.
            if (!ImageRegistries.NamesRegistry(image) && await FindLocalAsync(image, cancellationToken) is ResolvedImage local)
                return local;

            var resolved = await registries.ResolveAsync(image, cancellationToken);
            await PullAsync(resolved.Reference, cancellationToken);
            return resolved;
        }
        catch (DockerApiException exception)
        {
            throw new InvalidOperationException($"Docker does not provide the image '{image}': {exception.Message}", exception);
        }
    }

    public async Task StartAsync(Launch launch, CancellationToken cancellationToken)
    {
        var memory = launch.MemoryMegabytes * 1024L * 1024;
        var parameters = new CreateContainerParameters
        {
            Name = launch.Name,
            Image = launch.Reference,
            Cmd = [launch.Command],
            User = User,
            Env =
            [
                $"{ServerProtocol.UrlVariable}={launch.Address}",
                $"{ServerProtocol.TokenVariable}={launch.Token}"
            ],
            Labels = new Dictionary<string, string> { [ServerLabel] = identity.Name },
            HostConfig = new HostConfig
            {
                ReadonlyRootfs = true,
                CapDrop = ["ALL"],
                SecurityOpt = ["no-new-privileges"],
                Memory = memory,
                MemorySwap = memory,
                NanoCPUs = (long)(launch.Cores * 1e9),
                PidsLimit = ProcessLimit,
                NetworkMode = options.Launcher.DockerNetwork ?? "bridge",
                // Docker Desktop knows this name by itself, and an engine on Linux does not.
                ExtraHosts = options.Launcher.DockerNetwork is null ? ["host.docker.internal:host-gateway"] : null,
                LogConfig = new LogConfig { Type = "json-file", Config = new Dictionary<string, string> { ["max-size"] = "10m", ["max-file"] = "1" } }
            }
        };

        await CreateAsync(parameters, cancellationToken);
        await docker.Containers.StartContainerAsync(launch.Name, new ContainerStartParameters(), cancellationToken);
    }

    public async Task<IReadOnlyList<LaunchedProgram>> ListAsync(CancellationToken cancellationToken)
    {
        var containers = await docker.Containers.ListContainersAsync(new ContainersListParameters
        {
            All = true,
            Filters = new Dictionary<string, IDictionary<string, bool>>
            {
                ["label"] = new Dictionary<string, bool> { [$"{ServerLabel}={identity.Name}"] = true }
            }
        }, cancellationToken);
        return await Task.WhenAll(containers.Select(container => DescribeAsync(container, cancellationToken)));
    }

    public async Task RemoveAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            await docker.Containers.RemoveContainerAsync(name, new ContainerRemoveParameters { Force = true }, cancellationToken);
        }
        catch (DockerContainerNotFoundException)
        {
            // Somebody else removed it.
        }
        catch (DockerApiException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
        {
            // Another replica is removing it.
        }
    }

    public void Dispose() => docker.Dispose();

    private async Task<ResolvedImage?> FindLocalAsync(string image, CancellationToken cancellationToken)
    {
        try
        {
            var local = await docker.Images.InspectImageAsync(image, cancellationToken);
            return new ResolvedImage(local.ID, local.ID);
        }
        catch (DockerImageNotFoundException)
        {
            return null;
        }
    }

    private async Task CreateAsync(CreateContainerParameters parameters, CancellationToken cancellationToken)
    {
        try
        {
            await docker.Containers.CreateContainerAsync(parameters, cancellationToken);
        }
        catch (DockerImageNotFoundException exception) when (parameters.Image.Contains('/'))
        {
            // The run waits meanwhile, and the server looks after the others.
            var loading = missingImages.GetOrAdd(parameters.Image, image => PullAsync(image, CancellationToken.None));
            if (loading.IsCompleted)
                missingImages.TryRemove(parameters.Image, out _);
            throw new InvalidOperationException(loading.Exception?.InnerException?.Message ?? "Docker loads the image again, because somebody deleted it.", exception);
        }
        catch (DockerApiException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
        {
            // The name exists, so the container was created before.
        }
    }

    private async Task PullAsync(string reference, CancellationToken cancellationToken)
    {
        var registry = registries.FindFor(reference);
        var credentials = new AuthConfig { Username = registry?.Username, Password = registry?.Password, ServerAddress = registry?.Host };
        string? error = null;
        await docker.Images.CreateImageAsync(
            new ImagesCreateParameters { FromImage = reference },
            credentials,
            new Progress<JSONMessage>(message => error ??= message.Error?.Message),
            cancellationToken);
        if (error is not null)
            throw new InvalidOperationException($"Docker cannot load the image '{reference}': {error}");
    }

    private async Task<LaunchedProgram> DescribeAsync(ContainerListResponse container, CancellationToken cancellationToken)
    {
        var name = container.Names![0].TrimStart('/');
        switch (container.State)
        {
            // The server stopped between creating and starting it, or the engine refused to start it.
            case "created" when container.Created.ToUniversalTime() + StartTime < DateTime.UtcNow:
                return new LaunchedProgram(name, ProgramState.Lost, "The container did not start.");
            case "created" or "restarting":
                return new LaunchedProgram(name, ProgramState.Waiting);
            case "exited" or "dead":
                return await DescribeEndAsync(name, cancellationToken);
            case "removing":
                return new LaunchedProgram(name, ProgramState.Lost, "The container was removed.");
            default:
                return new LaunchedProgram(name, ProgramState.Running);
        }
    }

    private async Task<LaunchedProgram> DescribeEndAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            var state = (await docker.Containers.InspectContainerAsync(name, cancellationToken)).State!;
            if (state.OOMKilled)
                return new LaunchedProgram(name, ProgramState.Ended, "The program needed more memory than the run requested.");
            // Checked after the memory limit, which kills a program too.
            if (InterruptedExitCodes.Contains((int)state.ExitCode))
                return new LaunchedProgram(name, ProgramState.Lost, "The container was stopped from outside.");
            var errors = await ReadErrorsAsync(name, cancellationToken);
            return new LaunchedProgram(name, ProgramState.Ended, ProgramEnd.Describe((int)state.ExitCode, errors));
        }
        catch (DockerContainerNotFoundException)
        {
            return new LaunchedProgram(name, ProgramState.Lost, "The container was removed.");
        }
        catch (DockerApiException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
        {
            // The engine is removing it at the moment, so its output is not available any more.
            return new LaunchedProgram(name, ProgramState.Lost, "The container was removed.");
        }
    }

    private async Task<string> ReadErrorsAsync(string name, CancellationToken cancellationToken)
    {
        using var stream = await docker.Containers.GetContainerLogsAsync(name, new ContainerLogsParameters
        {
            ShowStderr = true,
            Tail = ProgramEnd.KeptLines.ToString(CultureInfo.InvariantCulture)
        }, cancellationToken);
        var (_, errors) = await stream.ReadOutputToEndAsync(cancellationToken);
        return errors;
    }
}
