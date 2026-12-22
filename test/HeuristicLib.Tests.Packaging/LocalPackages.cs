using System.Diagnostics;

namespace HEAL.HeuristicLib.Tests.Packaging;

public sealed class LocalPackages
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    // xUnit creates class fixtures even when it skips all explicit tests, so the first test that runs packs instead.
    private readonly Lazy<Task<string>> version = new(PackAsync);

    public static string ConsumersPath { get; } = Path.Combine(RepositoryRoot, "test", "Fixtures", "PackageConsumer");

    public async Task<(int ExitCode, string Log)> RunConsumerCommandAsync(params string[] arguments)
    {
        return await RunDotnetAsync(ConsumersPath, [.. arguments, $"-p:HeuristicLibVersion={await version.Value}"]);
    }

    public async Task<string> GetPackagePathAsync(string id)
    {
        return Path.Combine(RepositoryRoot, "artifacts", "package-tests", "feed", $"{id}.{await version.Value}.nupkg");
    }

    private static async Task<string> PackAsync()
    {
        // The previous run stays available for inspection until the next one starts.
        var output = Path.Combine(RepositoryRoot, "artifacts", "package-tests");
        if (Directory.Exists(output))
        {
            Directory.Delete(output, recursive: true);
        }

        // A new version for each run keeps NuGet and incremental builds from reusing an earlier pack.
        var version = $"0.0.0-test.{DateTime.UtcNow:yyyyMMddHHmmss}";

        // The separate artifacts path leaves the build output of the checkout untouched.
        var (exitCode, log) = await RunDotnetAsync(
            RepositoryRoot,
            "pack", "HEAL.HeuristicLib.slnx",
            "--configuration", "Release",
            "--artifacts-path", Path.Combine(output, "build"),
            "--output", Path.Combine(output, "feed"),
            $"-p:Version={version}");
        exitCode.ShouldBe(0, log);

        return version;
    }

    private static async Task<(int ExitCode, string Log)> RunDotnetAsync(string workingDirectory, params string[] arguments)
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Build servers would outlive the command and keep its output streams and the packaged analyzers open.
        var startInfo = new ProcessStartInfo("dotnet", [.. arguments, "--disable-build-servers"])
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            Environment = { ["DOTNET_CLI_UI_LANGUAGE"] = "en-US" }
        };

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // An abandoned command would keep writing to the folder that the next run deletes.
            process.Kill(entireProcessTree: true);
            throw;
        }

        return (process.ExitCode, $"dotnet {string.Join(' ', arguments)}\n{await output}{await error}");
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "HEAL.HeuristicLib.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("The repository root was not found above the test output directory.");
    }
}
