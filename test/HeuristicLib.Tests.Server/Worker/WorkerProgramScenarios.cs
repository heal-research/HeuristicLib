using System.Diagnostics;
using System.Text.Json.Nodes;

namespace HEAL.HeuristicLib.Tests.Server;

// Starts the program of an image without a server, as its author does to try it.
public sealed class WorkerProgramScenarios
{
    [Fact]
    public async Task DescribeWritesWhatTheProgramOffers()
    {
        var (exitCode, output) = await RunProgramAsync("describe");

        exitCode.ShouldBe(0);
        var problems = output.ShouldHaveSingleItem()["problems"]!.AsArray();
        problems.Select(problem => (string)problem!["id"]!).ShouldBe(["clinic", "ward"]);
        problems[0]!["data"].ShouldBeNull();
        problems[1]!["data"]!["schema"]!["required"]!.AsArray().Select(name => (string)name!).ShouldBe(["nurses", "days", "demand"]);
        problems[1]!["configurationSchema"]!.ToJsonString().ShouldContain("Shifts.ChangeShift");
    }

    [Fact]
    public async Task RunWritesEveryResultAndTheOutcomeAsTheLastLine()
    {
        var job = Job("clinic", generations: 50);

        var (exitCode, output) = await RunProgramAsync("run", job);
        var (_, repeated) = await RunProgramAsync("run", job);

        exitCode.ShouldBe(0);
        output[^1].ToJsonString().ShouldBe("""{"event":"end","outcome":"completed"}""");
        RowsOf(output, "population-quality").Count.ShouldBe(50);
        var solution = output.Last(message => (string)message["event"]! == "value")["value"]!;
        ((double)solution["quality"]![0]!).ShouldBe((double)RowsOf(output, "best-quality")[^1]![1]!);
        // The messages can be cut differently, but not their rows.
        RowsOf(repeated, "population-quality").ToJsonString().ShouldBe(RowsOf(output, "population-quality").ToJsonString());
    }

    [Fact]
    public async Task ARejectedConfigurationComesBackWithItsReport()
    {
        var job = Job("clinic", generations: 5);
        job["configuration"]!["root"]!["parameters"]!["Mutator"] = new JsonObject { ["type"] = "RealVector.GaussianMutator" };

        var (exitCode, output) = await RunProgramAsync("run", job);

        exitCode.ShouldBe(1);
        var end = output.ShouldHaveSingleItem();
        ((string)end["outcome"]!).ShouldBe("rejected");
        var diagnostic = end["report"]!["diagnostics"]![0]!;
        ((string)diagnostic["code"]!, (string)diagnostic["path"]!).ShouldBe(("incompatible-type", "root.Mutator"));
    }

    [Fact]
    public async Task DataThatTheProgramCannotReadFailsWithAReason()
    {
        var (exitCode, output) = await RunProgramAsync("run", Job("ward", generations: 5, new JsonObject { ["nurses"] = 3 }));

        exitCode.ShouldBe(1);
        var end = output.ShouldHaveSingleItem();
        ((string)end["outcome"]!).ShouldBe("failed");
        ((string)end["message"]!).ShouldContain("demand");
    }

    private static JsonObject Job(string problem, int generations, JsonObject? data = null)
    {
        return new JsonObject { ["problem"] = problem, ["configuration"] = ShiftPlans.Search(generations), ["seed"] = 42, ["data"] = data };
    }

    private static JsonArray RowsOf(IEnumerable<JsonNode> output, string table)
    {
        var rows = output.Where(message => (string)message["event"]! == "rows" && (string)message["result"]! == table);
        return new JsonArray([.. rows.SelectMany(message => message["rows"]!.AsArray()).Select(row => row!.DeepClone())]);
    }

    private static async Task<(int ExitCode, List<JsonNode> Output)> RunProgramAsync(string command, JsonObject? job = null)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var process = Process.Start(new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, ShiftPlans.Program), command])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        })!;
        await process.StandardInput.WriteAsync(job?.ToJsonString());
        process.StandardInput.Close();
        var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        return (process.ExitCode, [.. output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(line => JsonNode.Parse(line)!)]);
    }
}
