#region interop-host-imports
using System.Text.Json;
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

    // The page quotes these parts of the answers.
    private const string QuotedMatches = """
        [
          {
            "id": "PipelineMutator",
            "compatibility": "conditional",
            "reason": {
              "code": "children-required",
              "message": "Execution support depends on the selected children."
            }
          },
          { "id": "RealVector.GaussianMutator", "compatibility": "compatible" }
        ]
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

    private const string QuotedReport = """
        {
          "version": 1,
          "isValid": false,
          "diagnostics": [
            {
              "code": "missing-input",
              "location": [
                { "name": "root" },
                { "name": "Mutator" },
                { "name": "Positions" }
              ],
              "path": "root.Mutator.Positions",
              "message": "missing required setting."
            },
            {
              "code": "missing-input",
              "location": [
                { "name": "root" },
                { "name": "Mutator" },
                { "name": "MutationStrength" }
              ],
              "path": "root.Mutator.MutationStrength",
              "message": "missing required setting."
            }
          ]
        }
        """;

    [Fact]
    public void TheHostAnswersEveryEntryAndOffersTheQuotedMutators()
    {
        var host = new SearchHost();
        var entries = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly).Types.Count;

        var offers = Matches(host.Choices(EmptyDraft, "Mutator"));

        offers.Count.ShouldBe(entries);
        Offered(offers).ShouldBe([
            ("Counted", "conditional"),
            ("PipelineMutator", "conditional"),
            ("RealVector.GaussianMutator", "compatible")
        ]);
        var quoted = JsonNode.Parse(QuotedMatches)!.AsArray();
        offers.Where(offer => quoted.Any(match => Id(match) == Id(offer))).Select(offer => offer!.ToJsonString())
            .ShouldBe(quoted.Select(match => match!.ToJsonString()));
        // The page states that every other entry is incompatible and gives a reason.
        offers.Where(offer => Compatibility(offer) == "incompatible")
            .ShouldAllBe(offer => !string.IsNullOrWhiteSpace(offer!["reason"]!["message"]!.GetValue<string>()));

        // The first request of the figure offers the genetic algorithm before anything is selected.
        Offered(Matches(host.Algorithms())).ShouldContain(("GeneticAlgorithm", "conditional"));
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
    public void TheHostSendsTheQuotedReportAndAcceptsTheCompletedDraft()
    {
        var host = new SearchHost();

        JsonNode.Parse(host.Check(Incomplete))!.ToJsonString().ShouldBe(JsonNode.Parse(QuotedReport)!.ToJsonString());
        host.Check(Complete).ShouldBe("""{"version":1,"isValid":true,"diagnostics":[]}""");
    }

    [Fact]
    public void TheSchemaListsTheEntriesThatFitTheMutationSlot()
    {
        var schema = JsonNode.Parse(new SearchHost().Schema())!;
        var entries = schema["$defs"]!;
        JsonNode Follow(JsonNode link) => entries[link["$ref"]!.GetValue<string>()["#/$defs/".Length..]]!;

        var slot = Follow(entries["GeneticAlgorithm"]!["properties"]!["parameters"]!["properties"]!["Mutator"]!);

        // The first alternative is a reference. The others are the entries that the host offers for the slot.
        slot["anyOf"]!.AsArray().Skip(1).Select(link => Follow(link!)["properties"]!["type"]!["const"]!.GetValue<string>())
            .ShouldBe(Offered(Matches(new SearchHost().Choices(EmptyDraft, "Mutator"))).Select(offer => offer.Id));
    }

    [Fact]
    public async Task TheHostRunsTheCheckedDocument()
    {
        var result = await new SearchHost().RunAsync(Complete, seed: 1, TestContext.Current.CancellationToken);

        // A random start in [-5.12, 5.12]^4 averages 35. The search ends close to the optimum of zero.
        JsonNode.Parse(result)!["best"]!.GetValue<double>().ShouldBeLessThan(0.1);
    }

    [Fact]
    public void AMessageOfTheHostKeepsTheFormats()
    {
        var request = JsonSerializer.Deserialize<CheckRequest>($$"""{"revision":7,"draft":{{Complete}}}""", JsonSerializerOptions.Web)!;

        var answer = JsonSerializer.Serialize(new SearchHost().Check(request), JsonSerializerOptions.Web);

        // The page quotes this answer.
        answer.ShouldBe("""{"revision":7,"report":{"version":1,"isValid":true,"diagnostics":[]}}""");
    }

    private static JsonArray Matches(string answer)
    {
        return JsonNode.Parse(answer)!["matches"]!.AsArray();
    }

    private static string Id(JsonNode? offer)
    {
        return offer!["id"]!.GetValue<string>();
    }

    private static string Compatibility(JsonNode? offer)
    {
        return offer!["compatibility"]!.GetValue<string>();
    }

    private static (string Id, string Compatibility)[] Offered(JsonArray offers)
    {
        return [.. offers
            .Where(offer => Compatibility(offer) != "incompatible")
            .Select(offer => (Id(offer), Compatibility(offer)))];
    }
}

#region interop-host-message
public sealed record CheckRequest(int Revision, ConfigurationDocument Draft);

public sealed record CheckAnswer(int Revision, ValidationReport Report);
#endregion interop-host-message

// The host of the external applications guide. Each public method answers one client request with a JSON string.
public sealed class SearchHost
{
    #region interop-host-setup
    private static readonly Type SearchType = typeof(IAlgorithm<RealVector, PopulationState<RealVector>>);

    private static readonly ExecutionSignature Execution =
        ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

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
        return catalog.FindCompatible(SearchType, Execution).ToJson();
    }

    public string Choices(string draft, string path)
    {
        return catalog.FindCompatible(ConfigurationJson.Read(draft), path, SearchType, Execution).ToJson();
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
        return catalog.CheckBuild(ConfigurationJson.Read(document), SearchType).ToJson();
    }
    #endregion interop-host-check

    #region interop-host-schema
    public string Schema()
    {
        return catalog.ToJsonSchema(SearchType, Execution);
    }
    #endregion interop-host-schema

    #region interop-host-message-check
    public CheckAnswer Check(CheckRequest request)
    {
        return new CheckAnswer(request.Revision, catalog.CheckBuild(request.Draft, SearchType));
    }
    #endregion interop-host-message-check

    #region interop-host-run
    public async Task<string> RunAsync(string document, int seed, CancellationToken cancellationToken)
    {
        var configuration = ConfigurationJson.Read(document);
        var algorithm = catalog.Build<IAlgorithm<RealVector, PopulationState<RealVector>>>(configuration);

        var finalState = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed),
            cancellationToken: cancellationToken);
        var best = finalState.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);
        return JsonSerializer.Serialize(new { best });
    }
    #endregion interop-host-run
}
