using HEAL.HeuristicLib.Worker;

namespace HEAL.HeuristicLib.Server;

/// <summary>An image that a platform can start.</summary>
/// <param name="Id">Identifies the exact content of the image.</param>
/// <param name="Reference">What the platform needs to start exactly this image.</param>
public sealed record ResolvedImage(string Id, string Reference);

/// <summary>A program to start.</summary>
/// <param name="Name">Identifies the program. Starting the same name twice starts it once.</param>
/// <param name="Reference">The image from <see cref="ILauncher.ResolveAsync"/>.</param>
/// <param name="Command">The command, such as <c>describe</c>.</param>
/// <param name="Address">Where the program fetches its work, for <see cref="ServerProtocol.UrlVariable"/>.</param>
/// <param name="Token">What gives access to it, for <see cref="ServerProtocol.TokenVariable"/>.</param>
/// <param name="Cores">The processor cores that the program can use.</param>
/// <param name="MemoryMegabytes">The memory that the program can use.</param>
/// <param name="MaximumSeconds">When the platform ends the program, even if the server is gone.</param>
/// <param name="Project">Whose share of the platform the program uses.</param>
/// <param name="Priority">When the program starts compared with others that wait.</param>
public sealed record Launch(
    string Name,
    string Reference,
    string Command,
    string Address,
    string Token,
    double Cores,
    int MemoryMegabytes,
    double MaximumSeconds,
    string Project,
    RunPriority Priority);

public enum ProgramState
{
    /// <summary>The platform has accepted the program but has not started it.</summary>
    Waiting,
    Running,

    /// <summary>The program ended by itself or reached a limit.</summary>
    Ended,

    /// <summary>The program ended for a reason of the platform, such as a computer that failed, or never started. Starting it again can help.</summary>
    Lost
}

/// <param name="Name">The name from <see cref="Launch.Name"/>.</param>
/// <param name="State">Where the program stands.</param>
/// <param name="Message">Why it waits or how it ended.</param>
public sealed record LaunchedProgram(string Name, ProgramState State, string? Message = null);

/// <summary>What the programs of this server can use together.</summary>
/// <param name="Cores">The processor cores.</param>
/// <param name="MemoryMegabytes">The memory.</param>
public sealed record Capacity(double Cores, double MemoryMegabytes)
{
    /// <summary>For a platform that decides itself how many programs it executes at once.</summary>
    public static Capacity Unlimited { get; } = new(double.PositiveInfinity, double.PositiveInfinity);

    /// <summary>Leaves a core and a quarter of the memory of a computer to its other programs.</summary>
    public static Capacity OfComputer(long cores, long memoryBytes)
    {
        const double BytesPerMegabyte = 1024 * 1024;
        return new Capacity(Math.Max(1, cores - 1), memoryBytes * 0.75 / BytesPerMegabyte);
    }
}

/// <summary>Starts the programs of images on a platform, such as a Docker engine or a cluster.</summary>
/// <remarks>
/// The server asks again and again what exists and corrects the difference to what should exist. A launcher therefore keeps no
/// state, and it does not matter whether the server was running when a program ended. Results do not pass through a launcher,
/// because each program sends them to the server.
/// </remarks>
public interface ILauncher
{
    /// <summary>Measures how much the platform can execute at once. The settings can replace the answer.</summary>
    Task<Capacity> GetCapacityAsync(CancellationToken cancellationToken);

    /// <summary>Finds the exact image behind a name, so that a changed tag cannot replace an approved image.</summary>
    /// <exception cref="InvalidOperationException">The image does not exist or is not accessible.</exception>
    Task<ResolvedImage> ResolveAsync(string image, CancellationToken cancellationToken);

    /// <summary>Hands a program to the platform, without waiting until it starts. Does nothing when the name exists.</summary>
    Task StartAsync(Launch launch, CancellationToken cancellationToken);

    /// <summary>Lists the programs of this server that the platform knows, also the ended ones.</summary>
    Task<IReadOnlyList<LaunchedProgram>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Ends a program and removes it. Does nothing when the platform does not know it.</summary>
    Task RemoveAsync(string name, CancellationToken cancellationToken);
}
