#region interop-host-imports
using System.Text.Json;
using System.Text.Json.Serialization;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
#endregion interop-host-imports
using System.Text.Json.Nodes;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration;

public sealed class InteropDocumentationSpecs
{
    // The drafts that the client of python-samples/Documentation/configuration_exchange.py submits, before and after it
    // supplies the mutation settings.
    private const string Incomplete = """
        {"version":1,"root":{"type":"GeneticAlgorithm","parameters":{
          "Creator":{"type":"RealVector.UniformDistributedCreator"},
          "Crossover":{"type":"RealVector.DiscreteCrossover"},
          "Mutator":{"type":"RealVector.GaussianMutator"}}}}
        """;

    private const string Complete = """
        {"version":1,"root":{"type":"GeneticAlgorithm","parameters":{
          "Creator":{"type":"RealVector.UniformDistributedCreator"},
          "Crossover":{"type":"RealVector.DiscreteCrossover"},
          "Mutator":{"type":"RealVector.GaussianMutator","parameters":{"Positions":1,"MutationStrength":0.1}},
          "MaximumGenerations":200}}}
        """;

    private const string EmptyDraft = """{"version":1,"root":{"type":"GeneticAlgorithm"}}""";

    // The page quotes these three answers.
    private const string QuotedMatch = """
        {
          "id": "RealVector.GaussianMutator",
          "compatibility": "Compatible",
          "reason": null
        }
        """;

    private const string QuotedMutatorSlot = """
        {
          "key": "Mutator",
          "required": true,
          "nullable": false,
          "participation": "child",
          "shape": { "kind": "configuration" }
        }
        """;

    private const string QuotedFeedback = """
        [
          {
            "path": "root.Mutator.Positions",
            "message": "missing required setting."
          },
          {
            "path": "root.Mutator.MutationStrength",
            "message": "missing required setting."
          }
        ]
        """;

    [Fact]
    public void TheHostAnswersEveryEntryAndOffersTheQuotedMutators()
    {
        var host = new SearchHost();
        var entries = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly).Types.Count;

        var offers = JsonNode.Parse(host.Choices(EmptyDraft, "Mutator"))!.AsArray();

        offers.Count.ShouldBe(entries);
        Offered(offers).ShouldBe([
            ("Counted", "Conditional"),
            ("PipelineMutator", "Conditional"),
            ("RealVector.GaussianMutator", "Compatible")
        ]);
        offers.Single(offer => Id(offer) == "RealVector.GaussianMutator")!.ToJsonString()
            .ShouldBe(JsonNode.Parse(QuotedMatch)!.ToJsonString());
        // The page states that every other entry is incompatible and gives a reason.
        offers.Where(offer => offer!["compatibility"]!.GetValue<string>() == "Incompatible")
            .ShouldAllBe(offer => !string.IsNullOrWhiteSpace(offer!["reason"]!.GetValue<string>()));

        // The first request of the figure offers the genetic algorithm before anything is selected.
        Offered(JsonNode.Parse(host.Algorithms())!.AsArray()).ShouldContain(("GeneticAlgorithm", "Conditional"));
    }

    [Fact]
    public void TheDescriptionListsTheQuotedMutatorSlotAmongTheRequiredChildren()
    {
        var inputs = JsonNode.Parse(new SearchHost().Describe("GeneticAlgorithm"))!["parameters"]!.AsArray();

        inputs.Single(input => input!["key"]!.GetValue<string>() == "Mutator")!.ToJsonString()
            .ShouldBe(JsonNode.Parse(QuotedMutatorSlot)!.ToJsonString());
        // The client of the page's Python script fills these slots.
        inputs.Where(input => input!["required"]!.GetValue<bool>())
            .Where(input => input!["participation"]!.GetValue<string>() == "child")
            .Select(input => input!["key"]!.GetValue<string>())
            .ShouldBe<string>(["Creator", "Crossover", "Mutator"]);
    }

    [Fact]
    public void TheHostReportsTheQuotedFeedbackAndAcceptsTheCompletedDraft()
    {
        var host = new SearchHost();

        JsonNode.Parse(host.Check(Incomplete))!.ToJsonString().ShouldBe(JsonNode.Parse(QuotedFeedback)!.ToJsonString());
        host.Check(Complete).ShouldBe("[]");
    }

    [Fact]
    public async Task TheHostRunsTheCheckedDocument()
    {
        var result = await new SearchHost().RunAsync(Complete, seed: 1, TestContext.Current.CancellationToken);

        // A random start in [-5.12, 5.12]^4 averages 35. The search ends close to the optimum of zero.
        JsonNode.Parse(result)!["best"]!.GetValue<double>().ShouldBeLessThan(0.1);
    }

    private static string Id(JsonNode? offer)
    {
        return offer!["id"]!.GetValue<string>();
    }

    private static (string Id, string Compatibility)[] Offered(JsonArray offers)
    {
        return [.. offers
            .Select(offer => (Id(offer), offer!["compatibility"]!.GetValue<string>()))
            .Where(offer => offer.Item2 != "Incompatible")];
    }
}

// The host of the external applications guide. Each public method answers one client request with a JSON string.
public sealed class SearchHost
{
    #region interop-host-setup
    private static readonly Type SearchType = typeof(IAlgorithm<RealVector, PopulationState<RealVector>>);

    private static readonly ExecutionSignature Execution =
        ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly ConfigurationCatalog catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private readonly TestFunctionProblem problem = new(new SphereFunction(4));

    public SearchHost()
    {
        catalog.Validate().ThrowIfInvalid();
    }
    #endregion interop-host-setup

    #region interop-host-offer
    public string Algorithms()
    {
        return Serialize(catalog.FindCompatible(SearchType, Execution));
    }

    public string Choices(string draft, string path)
    {
        return Serialize(catalog.FindCompatible(ConfigurationJson.Read(draft), path, SearchType, Execution));
    }

    private static string Serialize(IEnumerable<ConfigurationMatch> matches)
    {
        return JsonSerializer.Serialize(
            matches.Select(match => new { match.Description.Id, match.Compatibility, match.Reason }), Json);
    }
    #endregion interop-host-offer

    #region interop-host-describe
    public string Describe(string id)
    {
        return catalog.Describe(id).ToJson();
    }
    #endregion interop-host-describe

    #region interop-host-check
    public string Check(string document)
    {
        var report = catalog.CheckBuild(ConfigurationJson.Read(document), SearchType);
        return JsonSerializer.Serialize(report.Diagnostics.Select(diagnostic => new { diagnostic.Path, diagnostic.Message }), Json);
    }
    #endregion interop-host-check

    #region interop-host-run
    public async Task<string> RunAsync(string document, int seed, CancellationToken cancellationToken)
    {
        var configuration = ConfigurationJson.Read(document);
        var algorithm = catalog.Build<IAlgorithm<RealVector, PopulationState<RealVector>>>(configuration);

        var finalState = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed),
            cancellationToken: cancellationToken);
        var best = finalState.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);
        return JsonSerializer.Serialize(new { best }, Json);
    }
    #endregion interop-host-run
}
