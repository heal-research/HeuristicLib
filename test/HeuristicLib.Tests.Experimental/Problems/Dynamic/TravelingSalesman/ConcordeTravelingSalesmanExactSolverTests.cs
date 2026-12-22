using System.Diagnostics;
using System.Globalization;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Problems.Dynamic.TravelingSalesman;

// Stand-ins replace the Concorde executable, which the repository does not contain.
public sealed class ConcordeTravelingSalesmanExactSolverTests : IDisposable
{
    private static readonly TravelingSalesmanDistanceMatrixProblemData Data = new(new RealMatrix(new double[3, 3]));
    private readonly string directory = Directory.CreateTempSubdirectory("HeuristicLib_ConcordeTests_").FullName;

    public void Dispose()
    {
        Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public void Solve_WithACanceledToken_StartsNoProcess()
    {
        var executable = Path.Combine(directory, "concorde.exe");
        // Starting this file would fail with another exception.
        File.WriteAllText(executable, "not an executable");
        var solver = new ConcordeTravelingSalesmanExactSolver(executable);

        Should.Throw<OperationCanceledException>(() => solver.Solve(Data, [0, 1, 2], new CancellationToken(canceled: true)));
    }

    [Fact]
    public async Task Solve_CanceledWhileConcordeRuns_StopsTheProcessAndDeletesItsDirectory()
    {
        var solver = new ConcordeTravelingSalesmanExactSolver(CreateScript("exec sleep 60"));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var solving = Task.Run(() => solver.Solve(Data, [0, 1, 2], cancellation.Token), CancellationToken.None);
        while (!File.Exists(StartedFile) && !solving.IsCompleted)
            await Task.Delay(10, TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(solving.WaitAsync(TimeSpan.FromSeconds(20), CancellationToken.None));
        var (processId, workingDirectory) = ReadStarted();
        Should.Throw<ArgumentException>(() => Process.GetProcessById(processId));
        Directory.Exists(workingDirectory).ShouldBeFalse();
    }

    // The timeout covers the process and its output, which a child process can keep open. It leaves the script time to
    // start on a busy machine, and ends well before the sleeps do.
    [Theory]
    [InlineData("exec sleep 60")]
    [InlineData("sleep 15 &")]
    public void Solve_WhenTheTimeoutExpires_StopsTheProcessAndKeepsItsDirectory(string command)
    {
        var solver = new ConcordeTravelingSalesmanExactSolver(CreateScript(command), TimeSpan.FromSeconds(3));

        Should.Throw<TimeoutException>(() => solver.Solve(Data, [0, 1, 2], TestContext.Current.CancellationToken));

        var (processId, workingDirectory) = ReadStarted();
        Should.Throw<ArgumentException>(() => Process.GetProcessById(processId));
        Directory.Exists(workingDirectory).ShouldBeTrue();
        Directory.Delete(workingDirectory, recursive: true);
    }

    private string StartedFile => Path.Combine(directory, "started");

    // A stand-in that writes its process id and working directory to StartedFile and then runs the command.
    private string CreateScript(string command)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The stand-in is a shell script, which Windows cannot start as an executable.");

        var executable = Path.Combine(directory, "concorde.exe");
        // The rename publishes the file only once it is written.
        File.WriteAllText(executable, $"#!/bin/sh\necho $$ > '{StartedFile}.tmp'\npwd >> '{StartedFile}.tmp'\nmv '{StartedFile}.tmp' '{StartedFile}'\n{command}\n");
        // The platform analyzer does not recognize the skip.
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        return executable;
    }

    private (int ProcessId, string WorkingDirectory) ReadStarted()
    {
        var lines = File.ReadAllLines(StartedFile);

        return (int.Parse(lines[0], CultureInfo.InvariantCulture), lines[1]);
    }
}
