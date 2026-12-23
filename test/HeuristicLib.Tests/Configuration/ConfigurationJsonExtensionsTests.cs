using System.Text.Json;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;
using Index = HEAL.HeuristicLib.Execution.ValidationSegment.Index;
using Key = HEAL.HeuristicLib.Execution.ValidationSegment.Key;
using Name = HEAL.HeuristicLib.Execution.ValidationSegment.Name;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Validation reports and compatibility answers in the JSON formats that clients outside .NET read.
public sealed class ConfigurationJsonExtensionsTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly ExecutionSignature Bounded =
        ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

    private static ParameterDescription MutatorSlot => Catalog.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>().Parameters["Mutator"];

    [Fact]
    public void AValidReportHasNoDiagnostics()
    {
        ValidationReport.Valid.ToJson().ShouldBe("""{"version":1,"isValid":true,"diagnostics":[]}""");
    }

    [Fact]
    public void ADiagnosticWritesItsCodeLocationPathAndMessage()
    {
        var report = Report(new ValidationDiagnostic(ConfigurationCodes.MissingInput,
            new ValidationLocation([new Name("root"), new Name("Mutator")]), "missing required setting."));

        report.ToJson().ShouldBe(
            """{"version":1,"isValid":false,"diagnostics":[{"code":"missing-input","location":[{"name":"root"},{"name":"Mutator"}],"path":"root.Mutator","message":"missing required setting."}]}""");
    }

    // The path escapes the quotes and the line break that the key segment keeps.
    [Fact]
    public void EveryKindOfSegmentKeepsItsExactValue()
    {
        const string id = "shared \"v2\".mutation\n";
        var location = new ValidationLocation([new Name("definitions"), new Key(id), new Name("ChildOperators"), new Index(2)]);

        var written = Diagnostics(Report(new ValidationDiagnostic("too-slow", location, "Runs for hours."))).ShouldHaveSingleItem()!;

        var segments = written["location"]!.AsArray();
        segments.Select(segment => segment!.AsObject().ShouldHaveSingleItem().Key).ShouldBe<string>(["name", "key", "name", "index"]);
        segments[1]!["key"]!.GetValue<string>().ShouldBe(id);
        segments[3]!["index"]!.GetValueKind().ShouldBe(JsonValueKind.Number);
        segments[3]!["index"]!.GetValue<int>().ShouldBe(2);
        written["path"]!.GetValue<string>().ShouldBe("definitions[\"shared \\\"v2\\\".mutation\\u000a\"].ChildOperators[2]");
    }

    [Fact]
    public void FindingsKeepTheirOrderAndAFindingOnTheCheckedConfigurationHasAnEmptyLocation()
    {
        var report = Report(
            new ValidationDiagnostic("too-slow", new ValidationLocation([new Name("PopulationSize")]), "Runs for hours."),
            new ValidationDiagnostic(ValidationCodes.InvalidConfiguration, new ValidationLocation([]), "needs a bound."));

        var written = Diagnostics(report);

        written.Select(diagnostic => diagnostic!["code"]!.GetValue<string>()).ShouldBe<string>(["too-slow", "invalid-configuration"]);
        written[1]!["location"]!.AsArray().ShouldBeEmpty();
        written[1]!["path"]!.GetValue<string>().ShouldBeEmpty();
    }

    // Replacing the surrogate would point the client at an input that does not exist. A message is only shown.
    [Fact]
    public void AnUnpairedSurrogateIsRejectedInALocationAndReplacedInAMessage()
    {
        var misplaced = new ValidationDiagnostic("too-slow", new ValidationLocation([new Name("Rate\ud800")]), "Runs for hours.");
        var misworded = new ValidationDiagnostic("too-slow", new ValidationLocation([new Name("Rate")]), "Runs for \ud800.");

        Should.Throw<JsonException>(() => Report(misplaced).ToJson());
        Diagnostics(Report(misworded))[0]!["message"]!.GetValue<string>().ShouldBe("Runs for \ufffd.");
    }

    [Fact]
    public void AnUnpairedSurrogateIsRejectedInAReasonCode()
    {
        var match = Catalog.FindCompatible(MutatorSlot, Bounded)[0] with { Reason = new CompatibilityReason("too-slow\ud800", "Runs for hours.") };

        Should.Throw<JsonException>(() => new[] { match }.ToJson());
    }

    [Fact]
    public void MatchesKeepTheirOrderAndOnlyADecidedReasonIsWritten()
    {
        var matches = Catalog.FindCompatible(MutatorSlot, Bounded);

        var root = JsonNode.Parse(matches.ToJson())!.AsObject();

        root.Select(member => member.Key).ShouldBe<string>(["version", "matches"]);
        root["version"]!.GetValue<int>().ShouldBe(1);
        var written = root["matches"]!.AsArray();
        written.Select(match => match!["id"]!.GetValue<string>()).ShouldBe(matches.Select(match => match.Description.Id));
        Match(written, "RealVector.GaussianMutator").ShouldBe("""{"id":"RealVector.GaussianMutator","compatibility":"compatible"}""");
        Match(written, "PipelineMutator").ShouldBe(
            """{"id":"PipelineMutator","compatibility":"conditional","reason":{"code":"children-required","message":"Execution support depends on the selected children."}}""");
        Match(written, "TournamentSelector").ShouldBe(
            """{"id":"TournamentSelector","compatibility":"incompatible","reason":{"code":"incompatible-type","message":"The configuration does not implement the slot contract."}}""");
    }

    [Fact]
    public void AHostCanSendOnlyTheCandidatesItOffers()
    {
        var matches = Catalog.FindCompatible(MutatorSlot, Bounded);

        matches.Where(match => match.Compatibility == ConfigurationCompatibility.Compatible).ToJson()
            .ShouldBe("""{"version":1,"matches":[{"id":"RealVector.GaussianMutator","compatibility":"compatible"}]}""");
        Catalog.Where((_, _) => false).FindCompatible(MutatorSlot).ToJson().ShouldBe("""{"version":1,"matches":[]}""");
    }

    private static ValidationReport Report(params ValidationDiagnostic[] diagnostics)
    {
        return new ValidationReport([.. diagnostics]);
    }

    private static JsonArray Diagnostics(ValidationReport report)
    {
        return JsonNode.Parse(report.ToJson())!["diagnostics"]!.AsArray();
    }

    private static string Match(JsonArray matches, string id)
    {
        return matches.Single(match => match!["id"]!.GetValue<string>() == id)!.ToJsonString();
    }
}
