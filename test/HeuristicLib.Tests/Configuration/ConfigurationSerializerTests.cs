using System.Text.Json;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Web frameworks pass messages to JsonSerializer. The types with a documented format must keep it there, whatever naming
// policy the host selects.
public sealed class ConfigurationSerializerTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    // The escaped and tagged values are the ones that a generic serializer would lose.
    private const string Document = """
        {"version":1,"root":{"type":"GeneticAlgorithm","parameters":{"Elites":{"$real":"1"},"Mutator":{"$ref":"mutation.v2"}}},"definitions":{"mutation.v2":{"type":"RealVector.GaussianMutator","parameters":{"Positions":1}}}}
        """;

    public static TheoryData<string> Hosts => ["default", "web", "snake"];

    [Theory]
    [MemberData(nameof(Hosts))]
    public void EveryAnswerKeepsItsFormatInsideAMessage(string host)
    {
        var document = ConfigurationJson.Read(Document);
        var report = Catalog.CheckBuild<IAlgorithm<RealVector>>(document);
        report.IsValid.ShouldBeFalse();
        var matches = Catalog.FindCompatible(typeof(IOperator<Mutation, RealVector>));
        var description = Catalog.Describe("RealVector.GaussianMutator");

        var message = JsonSerializer.SerializeToNode(new
        {
            document,
            report,
            diagnostic = report.Diagnostics[0],
            location = report.Diagnostics[0].Location,
            segments = report.Diagnostics[0].Location.Segments,
            description,
            matches
        }, Options(host))!;

        var written = JsonNode.Parse(report.ToJson())!;
        ShouldBeJson(message["document"], JsonNode.Parse(ConfigurationJson.Write(document)));
        ShouldBeJson(message["report"], written);
        ShouldBeJson(message["diagnostic"], written["diagnostics"]![0]);
        ShouldBeJson(message["location"], written["diagnostics"]![0]!["location"]);
        ShouldBeJson(message["segments"], written["diagnostics"]![0]!["location"]);
        ShouldBeJson(message["description"], JsonNode.Parse(description.ToJson()));
        ShouldBeJson(message["matches"], JsonNode.Parse(matches.ToJson())!["matches"]);
    }

    [Fact]
    public void ADocumentIsReadFromAMessage()
    {
        var request = JsonSerializer.Deserialize<Request>($$"""{"path":"Mutator","draft":{{Document}}}""", JsonSerializerOptions.Web)!;

        request.Draft.ShouldBe(ConfigurationJson.Read(Document));
    }

    [Fact]
    public void AMalformedDocumentInAMessageNamesItsFaultyField()
    {
        const string request = """{"path":"Mutator","draft":{"version":1,"root":{"type":"GeneticAlgorithm","other":1}}}""";

        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<Request>(request, JsonSerializerOptions.Web))
            .Message.ShouldStartWith("$.root.other: Unexpected definition field.");
    }

    [Fact]
    public void AnAnswerCannotBeReadBack()
    {
        Should.Throw<NotSupportedException>(() => JsonSerializer.Deserialize<ValidationReport>(ValidationReport.Valid.ToJson()));
    }

    private sealed record Request(string Path, ConfigurationDocument Draft);

    private static JsonSerializerOptions Options(string host)
    {
        return host switch
        {
            "web" => JsonSerializerOptions.Web,
            "snake" => new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, WriteIndented = true },
            _ => JsonSerializerOptions.Default
        };
    }

    private static void ShouldBeJson(JsonNode? actual, JsonNode? expected)
    {
        actual!.ToJsonString().ShouldBe(expected!.ToJsonString());
    }
}
