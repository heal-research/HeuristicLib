using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using HEAL.HeuristicLib.Worker;

namespace HEAL.HeuristicLib.Server;

/// <summary>Starts programs as normal processes of this computer.</summary>
/// <remarks>
/// The name of an image is the path of a .NET program here. Such a program can do everything that the server can, so this is for
/// programs of your own on your own computer. It needs no Docker. A server that restarts forgets its processes and starts the runs
/// again. The old processes notice this at their next message and end.
/// </remarks>
public sealed class ProcessLauncher : ILauncher, IDisposable
{
    private readonly ConcurrentDictionary<string, StartedProcess> processes = new();

    public Task<Capacity> GetCapacityAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(Capacity.OfComputer(Environment.ProcessorCount, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes));
    }

    public async Task<ResolvedImage> ResolveAsync(string image, CancellationToken cancellationToken)
    {
        if (!File.Exists(image))
            throw new InvalidOperationException($"There is no program '{image}'.");
        var path = Path.GetFullPath(image);
        // Covers the libraries beside the program, as an image does.
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(Path.GetFileName(path)));
        foreach (var file in Directory.EnumerateFiles(Path.GetDirectoryName(path)!, "*.dll").Order(StringComparer.Ordinal))
            hash.AppendData(await File.ReadAllBytesAsync(file, cancellationToken));
        return new ResolvedImage($"sha256:{Convert.ToHexStringLower(hash.GetHashAndReset())}", path);
    }

    public Task StartAsync(Launch launch, CancellationToken cancellationToken)
    {
        processes.GetOrAdd(launch.Name, _ => StartedProcess.Start(launch));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LaunchedProgram>> ListAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyList<LaunchedProgram>>([.. processes.Select(process => process.Value.Describe(process.Key))]);
    }

    public Task RemoveAsync(string name, CancellationToken cancellationToken)
    {
        if (processes.TryRemove(name, out var process))
            process.Dispose();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        foreach (var name in processes.Keys)
        {
            if (processes.TryRemove(name, out var process))
                process.Dispose();
        }
    }

    private sealed class StartedProcess : IDisposable
    {
        private readonly Process process;
        private readonly ConcurrentQueue<string> errors = new();

        private StartedProcess(Process process)
        {
            this.process = process;
        }

        public static StartedProcess Start(Launch launch)
        {
            // The user of this launcher runs programs of their own, with the .NET installation that their search path names.
#pragma warning disable S4036
            var start = launch.Reference.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                ? new ProcessStartInfo("dotnet", [launch.Reference, launch.Command])
                : new ProcessStartInfo(launch.Reference, [launch.Command]);
#pragma warning restore S4036
            start.RedirectStandardError = true;
            start.Environment[ServerProtocol.UrlVariable] = launch.Address;
            start.Environment[ServerProtocol.TokenVariable] = launch.Token;

            var started = new StartedProcess(new Process { StartInfo = start });
            started.process.ErrorDataReceived += (_, line) => started.Keep(line.Data);
            started.process.Start();
            started.process.BeginErrorReadLine();
            return started;
        }

        public LaunchedProgram Describe(string name)
        {
            return process.HasExited
                ? new LaunchedProgram(name, ProgramState.Ended, ProgramEnd.Describe(process.ExitCode, string.Join('\n', errors)))
                : new LaunchedProgram(name, ProgramState.Running);
        }

        public void Dispose()
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            process.Dispose();
        }

        private void Keep(string? line)
        {
            if (line is null)
                return;
            errors.Enqueue(line);
            while (errors.Count > ProgramEnd.KeptLines)
                errors.TryDequeue(out _);
        }
    }
}
