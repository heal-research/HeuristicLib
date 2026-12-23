using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace HEAL.HeuristicLib.Tests.Server;

// Runs programs behind the server as processes of this computer, in place of containers.
public sealed class RunScenarios
{
    private const string FaultyImage = "HEAL.HeuristicLib.Tests.FaultyImage.dll";
    private const string StandardProblems = "HEAL.HeuristicLib.Samples.StandardProblems.dll";

    [Fact]
    public async Task ARunStoresWhatItsEventsShow()
    {
        await using var server = await RunningServer.StartAsync(FaultyImage);

        var run = await server.SubmitAsync(Request("none"));
        var events = await server.FollowAsync(run);
        var info = await server.WaitForEndAsync(run);

        ((string)info["status"]!).ShouldBe("completed");
        ((string)events[^1].Data["status"]!).ShouldBe("completed");
        foreach (var name in new[] { "best-quality", "population-quality" })
        {
            var stored = (await server.GetAsync($"{run}/results/{name}"))["rows"]!.ToJsonString();
            RunningServer.RowsOf(events, name).ToJsonString().ShouldBe(stored);
        }
        (await server.GetAsync($"{run}/results/population-quality"))["rows"]!.AsArray().Count.ShouldBe(20);
        var history = (await server.GetAsync($"{run}/history")).AsArray();
        history.Select(change => (string)change!["status"]!).ShouldBe(["queued", "running", "completed"]);
    }

    [Fact]
    public async Task AnAlgorithmFromCodeFindsTheSameSolutionAtTheServer()
    {
        const int Seed = 7;
        await using var server = await RunningServer.StartAsync(StandardProblems);
        var function = new SphereFunction(dimension: 5);
        var algorithm = new GeneticAlgorithm<RealVector>
        {
            Creator = new UniformDistributedCreator(),
            Crossover = new DiscreteCrossover(),
            Mutator = new GaussianMutator(1, 0.3),
            PopulationSize = 20,
            MaximumGenerations = 40
        };

        var local = await algorithm.CreateRun(new TestFunctionProblem(function), RandomNumberGenerator.Create(Seed), cancellationToken: TestContext.Current.CancellationToken).CompleteAsync();
        var document = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly).Export(algorithm);
        var run = await server.SubmitAsync(new JsonObject
        {
            ["image"] = server.Image,
            ["problem"] = "test-function",
            ["data"] = new JsonObject { ["function"] = "sphere", ["dimension"] = 5 },
            ["configuration"] = JsonNode.Parse(ConfigurationJson.Write(document)),
            ["seed"] = Seed
        });
        var info = await server.WaitForEndAsync(run);

        ((string)info["status"]!).ShouldBe("completed");
        ((double)info["quality"]![0]!).ShouldBe(local.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]));
    }

    [Fact]
    public async Task AnImageBringsTypesOfItsOwnAndTakesDataWithEachRun()
    {
        await using var server = await RunningServer.StartAsync(ShiftPlans.Program);
        var problems = (await server.GetAsync($"/images/{server.Image}"))["description"]!["problems"]!.AsArray();
        problems.Select(problem => (string)problem!["id"]!).ShouldBe(["clinic", "ward"]);

        // Two nurses cover one early and one late shift a day, at most without any cost.
        var data = JsonNode.Parse("""{"nurses":2,"days":3,"demand":{"early":1,"late":1,"night":0}}""")!;
        var run = await server.SubmitAsync(new JsonObject
        {
            ["image"] = server.Image,
            ["problem"] = "ward",
            ["data"] = data,
            ["configuration"] = ShiftPlans.Search(generations: 200),
            ["seed"] = 42
        });
        var info = await server.WaitForEndAsync(run);

        ((string)info["status"]!).ShouldBe("completed");
        ((double)info["quality"]![0]!).ShouldBe(0);
        // The plan has the size that the data asks for.
        var solution = await server.GetAsync($"{run}/results/best-solution");
        solution["value"]!["nurses"]!.AsArray().Select(shifts => shifts!.AsArray().Count).ShouldBe([3, 3]);
    }

    [Fact]
    public async Task ARunShowsTheReportOfAConfigurationThatItsImageRejects()
    {
        await using var server = await RunningServer.StartAsync(FaultyImage);
        var request = Request("none");
        request["configuration"]!["root"]!["parameters"]!["Mutator"] = new JsonObject { ["type"] = "Permutation.InversionMutator" };

        var info = await server.WaitForEndAsync(await server.SubmitAsync(request));

        ((string)info["status"]!).ShouldBe("failed");
        ((string)info["report"]!["diagnostics"]![0]!["path"]!).ShouldBe("root.Mutator");
    }

    [Theory]
    [InlineData("exception", "failed", "on purpose")]
    [InlineData("crash", "failed", "exit code 7")]
    [InlineData("hang", "canceled", "limit of 2 seconds")]
    public async Task ARunThatCannotCompleteEndsOnceWithAReason(string fault, string status, string reason)
    {
        await using var server = await RunningServer.StartAsync(FaultyImage);
        var request = Request(fault);
        request["resources"] = new JsonObject { ["maximumSeconds"] = 2 };

        var info = await server.WaitForEndAsync(await server.SubmitAsync(request));

        ((string)info["status"]!).ShouldBe(status);
        ((string)info["message"]!).ShouldContain(reason);
        ((int)info["attempt"]!).ShouldBe(1);
    }

    [Fact]
    public async Task AProgramOutlastsAProxyThatHasLostItsServer()
    {
        var proxy = new ProxyWithoutServer();
        await using var server = await RunningServer.StartAsync(StandardProblems, services => services.AddSingleton<IStartupFilter>(proxy));
        proxy.Refuse(requests: 3);

        var info = await server.WaitForEndAsync(await server.SubmitAsync(new JsonObject
        {
            ["image"] = server.Image,
            ["problem"] = "test-function",
            ["data"] = new JsonObject { ["function"] = "sphere", ["dimension"] = 2 },
            ["configuration"] = Request("none")["configuration"]!.DeepClone()
        }));

        ((string)info["status"]!).ShouldBe("completed");
        ((int)info["attempt"]!).ShouldBe(1);
        proxy.Refused.ShouldBe(3);
    }

    [Fact]
    public async Task ACanceledRunKeepsItsResultsAndARestartedOneBeginsAnew()
    {
        await using var server = await RunningServer.StartAsync(FaultyImage);
        var run = await server.SubmitAsync(Request("none", generations: null, millisecondsPerEvaluation: 1));
        await server.WaitForAsync(run, info => info["quality"] is not null);

        (await server.PostAsync($"{run}/cancel")).ShouldBe(HttpStatusCode.Accepted);
        var canceled = await server.WaitForEndAsync(run);
        ((string)canceled["status"]!).ShouldBe("canceled");
        canceled["quality"].ShouldNotBeNull();
        (await server.PostAsync($"{run}/cancel")).ShouldBe(HttpStatusCode.Conflict);

        (await server.PostAsync($"{run}/restart")).ShouldBe(HttpStatusCode.Accepted);
        var restarted = await server.WaitForAsync(run, info => (int)info["attempt"]! == 2 && info["quality"] is not null);
        ((string)restarted["status"]!).ShouldBe("running");
        await server.PostAsync($"{run}/cancel");
    }

    [Fact]
    public async Task ABatchRunsAsOneUnitAndExportsATable()
    {
        await using var server = await RunningServer.StartAsync(FaultyImage);
        var runs = new JsonArray();
        foreach (var generations in new[] { 5, 10 })
        {
            var request = Request("none", generations);
            request["labels"] = new JsonObject { ["generations"] = $"{generations}" };
            runs.Add(request);
        }

        var batch = await server.CreateAsync("/batches", new JsonObject { ["name"] = "Comparison", ["runs"] = runs });
        await server.WaitForAsync(batch, info => (int)info["runs"]!["completed"]! == 2);
        var table = (await server.Client.GetStringAsync($"{batch}/runs.csv", TestContext.Current.CancellationToken)).Split("\r\n");

        table[0].ShouldBe("run,problem,status,seed,attempt,seconds,quality,generations");
        table[1..3].Select(row => row.Split(',')[^1]).ShouldBe(["5", "10"]);

        // One wrong run keeps all others from being stored.
        runs[1]!["problem"] = "unknown";
        (await server.Client.PostAsJsonAsync("/batches", new JsonObject { ["name"] = "Wrong", ["runs"] = runs.DeepClone() }, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await server.GetAsync("/batches")).AsArray().ShouldHaveSingleItem();
        (await server.GetAsync("/runs")).AsArray().Count.ShouldBe(2);
    }

    [Fact]
    public async Task ALongRunKeepsTheShapeOfItsCurveButNotEveryRow()
    {
        await using var server = await RunningServer.StartAsync(FaultyImage);

        var run = await server.SubmitAsync(Request("none", generations: 10_000));
        await server.WaitForEndAsync(run);

        var evaluations = (await server.GetAsync($"{run}/results/population-quality"))["rows"]!.AsArray().Select(row => (long)row![0]!).ToList();
        // Every generation of the beginning, and then steps of at most a thousandth of the way so far.
        evaluations.Take(1999).Zip(evaluations.Skip(1)).ShouldAllBe(pair => pair.Second - pair.First == evaluations[1] - evaluations[0]);
        evaluations.Zip(evaluations.Skip(1)).ShouldAllBe(pair => pair.Second <= pair.First * 1.001 + 20);
        evaluations.Count.ShouldBeInRange(3000, 5000);
    }

    private static JsonObject Request(string fault, int? generations = 20, double millisecondsPerEvaluation = 0)
    {
        var limit = generations is int number ? number.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null";
        return JsonNode.Parse($$$"""
            {
              "image": "{{{Path.Combine(AppContext.BaseDirectory, FaultyImage).Replace('\\', '/')}}}",
              "problem": "faulty",
              "data": {"fault": "{{{fault}}}", "atEvaluation": 50, "millisecondsPerEvaluation": {{{JsonSerializer.Serialize(millisecondsPerEvaluation)}}}},
              "seed": 42,
              "configuration": {"version": 1, "root": {"type": "GeneticAlgorithm", "parameters": {
                "Creator": {"type": "RealVector.UniformDistributedCreator"},
                "Crossover": {"type": "RealVector.DiscreteCrossover"},
                "Mutator": {"type": "RealVector.GaussianMutator", "parameters": {"Positions": 1, "MutationStrength": 0.1}},
                "PopulationSize": 10,
                "MaximumGenerations": {{{limit}}}
              } } }
            }
            """)!.AsObject();
    }

    // Answers some requests of programs like a proxy that does not know its server at the moment.
    private sealed class ProxyWithoutServer : IStartupFilter
    {
        private int remaining;
        private int refused;

        public int Refused => refused;

        public void Refuse(int requests) => remaining = requests;

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                app.Use(async (context, answer) =>
                {
                    if (context.Request.Path.StartsWithSegments("/worker/runs") && Interlocked.Decrement(ref remaining) >= 0)
                    {
                        Interlocked.Increment(ref refused);
                        context.Response.StatusCode = StatusCodes.Status404NotFound;
                        return;
                    }
                    await answer(context);
                });
                next(app);
            };
        }
    }
}
