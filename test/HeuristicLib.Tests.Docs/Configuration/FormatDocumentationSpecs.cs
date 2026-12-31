using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration;

// Pins the JSON that the configuration document format page quotes.
public sealed class FormatDocumentationSpecs
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(NudgeMutator).Assembly);

    private const string SharedDocument = """
        {
          "version": 1,
          "root": {
            "type": "PipelineOperator",
            "parameters": {
              "ChildOperators": [
                {
                  "$ref": "node1"
                },
                {
                  "$ref": "node1"
                }
              ]
            }
          },
          "definitions": {
            "node1": {
              "type": "Example.NudgeMutator",
              "parameters": {
                "MaxDegreeOfParallelism": 1,
                "Moves": 1,
                "Step": 0.25
              }
            }
          }
        }
        """;

    private const string NudgeSchema = """
        {
          "description": "Moves random coordinates up or down by `Step`.",
          "type": "object",
          "properties": {
            "type": { "const": "Example.NudgeMutator" },
            "parameters": {
              "type": "object",
              "properties": {
                "Step": { "description": "The distance of one move.", "$ref": "#/$defs/real" },
                "Moves": {
                  "description": "The number of moves. Each one draws its coordinate anew.",
                  "$ref": "#/$defs/integer",
                  "default": 1
                },
                "MaxDegreeOfParallelism": {
                  "description": "The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for `ParallelOptions.MaxDegreeOfParallelism`.",
                  "$ref": "#/$defs/integer",
                  "default": 1
                }
              },
              "required": ["Step"],
              "additionalProperties": false
            }
          },
          "required": ["type", "parameters"],
          "additionalProperties": false
        }
        """;

    private const string MissingStepReport = """
        {
          "version": 1,
          "isValid": false,
          "diagnostics": [
            {
              "code": "missing-input",
              "location": [
                { "name": "definitions" },
                { "key": "mutation.v2" },
                { "name": "ChildOperators" },
                { "index": 0 },
                { "name": "Step" }
              ],
              "path": "definitions[\"mutation.v2\"].ChildOperators[0].Step",
              "message": "missing required setting."
            }
          ]
        }
        """;

    private const string MutationSlotAnswer = """
        {
          "version": 1,
          "matches": [
            {
              "id": "PipelineOperator",
              "compatibility": "conditional",
              "reason": {
                "code": "children-required",
                "message": "Execution support depends on the selected children."
              }
            },
            { "id": "RealVector.GaussianMutator", "compatibility": "compatible" }
          ]
        }
        """;

    private const string NudgeDescription = """
        {
          "version": 1,
          "id": "Example.NudgeMutator",
          "description": "Moves random coordinates up or down by `Step`.",
          "isBound": true,
          "parameters": [
            {
              "key": "Step",
              "description": "The distance of one move.",
              "required": true,
              "nullable": false,
              "participation": "setting",
              "shape": {
                "kind": "real"
              }
            },
            {
              "key": "Moves",
              "description": "The number of moves. Each one draws its coordinate anew.",
              "required": false,
              "nullable": false,
              "participation": "setting",
              "shape": {
                "kind": "integer"
              },
              "defaultValue": 1
            },
            {
              "key": "MaxDegreeOfParallelism",
              "description": "The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for `ParallelOptions.MaxDegreeOfParallelism`.",
              "required": false,
              "nullable": false,
              "participation": "setting",
              "shape": {
                "kind": "integer"
              },
              "defaultValue": 1
            }
          ]
        }
        """;

    [Fact]
    public void ARepeatedInstanceBecomesOneNamedDefinition()
    {
        var nudge = new NudgeMutator(0.25);
        var shared = Catalog.Export(nudge.Then(nudge));
        var separate = Catalog.Export(nudge.Then(nudge with { }));

        // The page quotes the shared document, indented.
        FormattedJson.Indented(ConfigurationJson.Write(shared)).ShouldBe(FormattedJson.Page(SharedDocument));
        separate.Definitions.Count.ShouldBe(0);
        separate.GetParameterValue("ChildOperators[0]").ShouldBeOfType<ConfigurationDefinition>().Type.ShouldBe("Example.NudgeMutator");
        separate.GetParameterValue("ChildOperators[1]").ShouldBeOfType<ConfigurationDefinition>().Type.ShouldBe("Example.NudgeMutator");

        var rebuiltShared = Catalog.Build<PipelineOperator<Mutation, RealVector>>(shared);
        var rebuiltSeparate = Catalog.Build<PipelineOperator<Mutation, RealVector>>(separate);
        rebuiltShared.ChildOperators[0].ShouldBeSameAs(rebuiltShared.ChildOperators[1]);
        rebuiltSeparate.ChildOperators[0].ShouldNotBeSameAs(rebuiltSeparate.ChildOperators[1]);
        rebuiltSeparate.ChildOperators[0].ShouldBe(rebuiltSeparate.ChildOperators[1]);
    }

    [Fact]
    public void ACatalogLimitsTheDepthThatReferencesReach()
    {
        var definitions = Enumerable.Range(2, 64).Select(level => ($"level{level}", level == 65
            ? new ConfigurationDefinition("Example.NudgeMutator", [("Step", 0.25)])
            : Pipeline(new ConfigurationValue.Reference($"level{level + 1}"))));
        var document = new ConfigurationDocument(Pipeline(new ConfigurationValue.Reference("level2")), [.. definitions]);

        // References keep the JSON flat, so the text itself is within its limit.
        var opened = ConfigurationJson.Read(ConfigurationJson.Write(document));

        Catalog.CheckBuild<IOperator<Mutation, RealVector>>(opened).Diagnostics.ShouldHaveSingleItem().ToString().ShouldBe(
            "definitions[\"level65\"]: exceeds the maximum depth of 64 nested configurations. Flatten the composition, for example by listing its steps in one pipeline.");
    }

    [Fact]
    public void JsonTextHoldsTwentyOneInlineListLevels()
    {
        ConfigurationJson.Read(ConfigurationJson.Write(Inline(21))).ShouldBe(Inline(21));
        Should.Throw<InvalidOperationException>(() => ConfigurationJson.Write(Inline(22)));

        static ConfigurationDocument Inline(int depth)
        {
            var current = new ConfigurationDefinition("Example.NudgeMutator", [("Step", 0.25)]);
            for (var level = 1; level < depth; level++)
                current = Pipeline(current);
            return new ConfigurationDocument(current);
        }
    }

    private static ConfigurationDefinition Pipeline(ConfigurationValue child)
    {
        return new("PipelineOperator", [("ChildOperators", new ConfigurationValue.Sequence([child]))]);
    }

    [Fact]
    public void ReadingKeepsEachNumberKind()
    {
        var document = ConfigurationJson.Read("""{"version":1,"root":{"type":"T","parameters":{"a":1,"b":1.0,"c":1e2,"d":{"$integer":"5"}}}}""");

        document.Root.Parameters["a"].ShouldBe(new ConfigurationValue.Integer(1));
        document.Root.Parameters["b"].ShouldBe(new ConfigurationValue.Real(1.0));
        document.Root.Parameters["c"].ShouldBe(new ConfigurationValue.Real(100.0));
        document.Root.Parameters["d"].ShouldBe(new ConfigurationValue.Integer(5));
        // The writer tags whole reals so that a client cannot turn them into integers.
        ConfigurationJson.Write(document).ShouldBe(
            """{"version":1,"root":{"type":"T","parameters":{"a":1,"b":{"$real":"1"},"c":{"$real":"100"},"d":5}}}""");
    }

    [Fact]
    public void TheWriterTagsOnlyNumbersThatPlainJsonCannotKeep()
    {
        var document = new ConfigurationDocument(new ConfigurationDefinition("T",
        [
            ("a", 1),
            ("b", ulong.MaxValue),
            ("c", 0.25),
            ("d", 1.0),
            ("e", -0.0),
            ("f", double.PositiveInfinity),
            ("g", double.NegativeInfinity),
            ("h", double.NaN),
            ("i", 0.125m)
        ]));

        var json = ConfigurationJson.Write(document);

        // The page's table lists each of these forms.
        json.ShouldBe("""{"version":1,"root":{"type":"T","parameters":{"a":1,"b":{"$integer":"18446744073709551615"},"c":0.25,"d":{"$real":"1"},"e":{"$real":"-0"},"f":{"$real":"Infinity"},"g":{"$real":"-Infinity"},"h":{"$real":"NaN"},"i":{"$decimal":"0.125"}}}}""");
        ConfigurationJson.Read(json).ShouldBe(document);
    }

    [Fact]
    public void TheLargestSafeIntegerIsTheLastPlainOne()
    {
        var document = new ConfigurationDocument(new ConfigurationDefinition("T",
            [("a", 9_007_199_254_740_991L), ("b", 9_007_199_254_740_992L), ("c", -9_007_199_254_740_992L)]));

        ConfigurationJson.Write(document).ShouldBe(
            """{"version":1,"root":{"type":"T","parameters":{"a":9007199254740991,"b":{"$integer":"9007199254740992"},"c":{"$integer":"-9007199254740992"}}}}""");
    }

    // The page quotes each diagnostic with its code. Moves is an int and Step a double.
    [Theory]
    [InlineData("""{"Moves":{"$integer":"2147483648"},"Step":0.25}""", "value-out-of-range", "root.Moves: cannot be represented by this setting.")]
    [InlineData("""{"Step":{"$decimal":"0.25"}}""", "invalid-value", "root.Step: expected a real number.")]
    [InlineData("""{"Step":9007199254740993}""", "value-out-of-range", "root.Step: cannot be represented by this setting.")]
    [InlineData("""{"Step":null}""", "invalid-value", "root.Step: null is not permitted.")]
    public void AValueThatDoesNotFitItsSettingIsReportedAtItsPath(string parameters, string code, string text)
    {
        var document = ConfigurationJson.Read("""{"version":1,"root":{"type":"Example.NudgeMutator","parameters":""" + parameters + "}}");

        var diagnostic = Catalog.CheckBuild<IOperator<Mutation, RealVector>>(document).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Code.ShouldBe(code);
        diagnostic.ToString().ShouldBe(text);
    }

    [Fact]
    public void AnExactIntegerFillsARealSetting()
    {
        var document = ConfigurationJson.Read("""{"version":1,"root":{"type":"Example.NudgeMutator","parameters":{"Step":2}}}""");

        Catalog.Build<NudgeMutator>(document).Step.ShouldBe(2.0);
    }

    [Fact]
    public void DiagnosticsInsideADefinitionNameTheDefinition()
    {
        var nudge = new NudgeMutator(0.25);
        var tooMany = (ConfigurationValue)(int.MaxValue + 1L);

        var shared = Catalog.Export(nudge.Then(nudge)).WithParameterValue("ChildOperators[0].Moves", tooMany);
        var separate = Catalog.Export(nudge.Then(nudge with { })).WithParameterValue("ChildOperators[1].Moves", tooMany);

        Catalog.CheckBuild<IOperator<Mutation, RealVector>>(shared).Diagnostics.ShouldHaveSingleItem().Path
            .ShouldBe("definitions[\"node1\"].Moves");
        Catalog.CheckBuild<IOperator<Mutation, RealVector>>(separate).Diagnostics.ShouldHaveSingleItem().Path
            .ShouldBe("root.ChildOperators[1].Moves");
    }

    // The page's table of locations.
    [Fact]
    public void ALocationKeepsNamesIndicesAndKeysApart()
    {
        var missing = new ConfigurationValue.Reference("missing");
        var document = new ConfigurationDocument(new ConfigurationDefinition("T",
            [("Children", new ConfigurationValue.Sequence([1, missing])), ("Area", new ConfigurationValue.Data([("center.x", missing)]))]),
            [("mutation.v2", new ConfigurationDefinition("T", [("Child", missing), ("Mutator.Rate", missing)]))]);

        document.ValidateReferences().Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe<string>(
        [
            "root.Area[\"center.x\"]", "root.Children[1]",
            "definitions[\"mutation.v2\"].Child", "definitions[\"mutation.v2\"].\"Mutator.Rate\""
        ]);
    }

    [Fact]
    public void AReportWritesEachLocationAsSegmentsAndAsText()
    {
        var pipeline = new ConfigurationDefinition("PipelineOperator",
            [("ChildOperators", new ConfigurationValue.Sequence([new ConfigurationDefinition("Example.NudgeMutator")]))]);
        var document = new ConfigurationDocument(
            new ConfigurationDefinition("PipelineOperator",
                [("ChildOperators", new ConfigurationValue.Sequence([new ConfigurationValue.Reference("mutation.v2")]))]),
            [("mutation.v2", pipeline)]);

        var json = Catalog.CheckBuild<IOperator<Mutation, RealVector>>(document).ToJson();

        // The page quotes the report, indented.
        json.ShouldBe(JsonNode.Parse(MissingStepReport)!.ToJsonString());
    }

    [Fact]
    public void ACompatibilityAnswerWritesTheDecisionAndReasonOfEachMatch()
    {
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));
        var bounded = ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

        var matches = Catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", bounded);

        // The page quotes these two matches of the answer, indented.
        var quoted = matches.Where(match => match.Description.Id is "PipelineOperator" or "RealVector.GaussianMutator").ToJson();
        quoted.ShouldBe(JsonNode.Parse(MutationSlotAnswer)!.ToJsonString());
    }

    // A client finds an input by the rule on the page: a name after a definition selects one of its parameters.
    [Fact]
    public void TheSegmentsLeadToTheInputInTheDocument()
    {
        const string json = """
            {"version":1,"root":{"type":"PipelineOperator","parameters":{"ChildOperators":[{"$ref":"mutation.v2"}]}},
             "definitions":{"mutation.v2":{"type":"PipelineOperator","parameters":{"ChildOperators":[
               {"type":"Example.RangeNudgeMutator","parameters":{"Steps":{"Minimum":0,"Maximum":"far"}}}]}}}}
            """;

        var finding = Catalog.CheckBuild<IOperator<Mutation, RealVector>>(ConfigurationJson.Read(json)).Diagnostics.ShouldHaveSingleItem();

        finding.Path.ShouldBe("definitions[\"mutation.v2\"].ChildOperators[0].Steps");
        finding.Location.Segments.Aggregate(JsonNode.Parse(json)!, Follow)["Maximum"]!.GetValue<string>().ShouldBe("far");
    }

    private static JsonNode Follow(JsonNode node, ValidationSegment segment)
    {
        return segment switch
        {
            ValidationSegment.Name name when node["type"] is not null => node["parameters"]![name.Value]!,
            ValidationSegment.Name name => node[name.Value]!,
            ValidationSegment.Index index => node[index.Value]!,
            ValidationSegment.Key key => (node["$data"] ?? node)[key.Value]!,
            _ => throw new NotSupportedException()
        };
    }

    // Reads the constants by reflection, so that a new code fails here until the page explains it.
    [Fact]
    public void ThePageListsEveryCode()
    {
        var codes = new[] { typeof(ConfigurationCodes), typeof(ValidationCodes) }.SelectMany(type => type.GetFields())
            .Select(field => (string)field.GetRawConstantValue()!);
        var page = File.ReadAllText(Path.Combine(FigureData.RepositoryRoot(), "docs", "reference", "configuration-format.md"));

        var tables = page[page.IndexOf("### Codes", StringComparison.Ordinal)..page.IndexOf("### Reports", StringComparison.Ordinal)]
            + page[page.IndexOf("## Compatibility answers", StringComparison.Ordinal)..];
        var listed = Regex.Matches(tables, "^\\| `(?<code>[a-z-]+)`", RegexOptions.Multiline).Select(match => match.Groups["code"].Value);

        listed.Distinct().ShouldBe<string>(codes, ignoreOrder: true);
    }

    [Fact]
    public void StructuredDataWithAReservedKeyIsEscaped()
    {
        var circle = new ConfigurationValue.Data([("type", "circle"), ("radius", 2)]);
        var nested = new ConfigurationValue.Data([("outer", new ConfigurationValue.Data([("$ref", "x")]))]);
        var document = new ConfigurationDocument(new ConfigurationDefinition("T", [("Area", circle), ("Link", nested)]));

        var json = ConfigurationJson.Write(document);

        // The page quotes both escaped values.
        json.ShouldBe("""{"version":1,"root":{"type":"T","parameters":{"Area":{"$data":{"radius":2,"type":"circle"}},"Link":{"outer":{"$data":{"$ref":"x"}}}}}}""");
        ConfigurationJson.Read(json).ShouldBe(document);
    }

    [Fact]
    public void AnUnpairedSurrogateCannotBeWritten()
    {
        var document = new ConfigurationDocument(new ConfigurationDefinition("T", [("Label", "\ud800")]));

        Should.Throw<JsonException>(() => ConfigurationJson.Write(document));
    }

    [Theory]
    [InlineData("""{"version":1,"root":{"type":"T"},"extra":1}""", "$.extra")]
    [InlineData("""{"version":1,"root":{"type":"T","other":1}}""", "$.root.other")]
    [InlineData("""{"version":1,"root":{"type":"T","parameters":{"a":1,"a":2}}}""", "$.root.parameters.a")]
    [InlineData("""{"version":1,"root":{"type":"T","parameters":{"a":{"$ref":"x","type":"T"}}}}""", "$.root.parameters.a")]
    [InlineData("""{"version":0,"root":{"type":"T"}}""", "$.version")]
    public void ReadingNamesTheFieldThatBreaksTheFormat(string json, string path)
    {
        Should.Throw<JsonException>(() => ConfigurationJson.Read(json)).Message.ShouldStartWith(path);
    }

    [Fact]
    public void UnknownTypesSettingsAndBrokenLinksSurviveReading()
    {
        const string json = """{"version":1,"root":{"type":"Future.Algorithm","parameters":{"Child":{"$ref":"missing"},"Speed":3}}}""";

        var document = ConfigurationJson.Read(json);

        ConfigurationJson.Write(document).ShouldBe(json);
        document.ValidateReferences().Diagnostics.ShouldHaveSingleItem().ToString().ShouldBe("root.Child: Missing definition 'missing'.");
    }

    [Fact]
    public void ALaterVersionIsKeptButCannotBeBuilt()
    {
        const string json = """{"version":2,"root":{"type":"Example.NudgeMutator","parameters":{"Step":0.25}}}""";

        var document = ConfigurationJson.Read(json);

        document.Version.ShouldBe(2);
        ConfigurationJson.Write(document).ShouldBe(json);
        // The page quotes this diagnostic.
        Catalog.CheckBuild<IOperator<Mutation, RealVector>>(document).Diagnostics.ShouldHaveSingleItem().ToString()
            .ShouldBe("version: The document has format version 2, but this library reads versions up to 1. Update the library to read it.");
    }

    [Fact]
    public void TheDescriptionListsEachInput()
    {
        var json = Catalog.Describe("Example.NudgeMutator").ToJson();

        // The page quotes the description, indented.
        FormattedJson.Indented(json).ShouldBe(FormattedJson.Page(NudgeDescription));
    }

    [Fact]
    public void TheSchemaListsTheSettingsOfAComponent()
    {
        var schema = JsonNode.Parse(Catalog.ToJsonSchema<IOperator<Mutation, RealVector>>())!;

        // The page quotes this entry.
        schema["$defs"]!["Example.NudgeMutator"]!.ToJsonString().ShouldBe(JsonNode.Parse(NudgeSchema)!.ToJsonString());
        schema["$schema"]!.GetValue<string>().ShouldBe("https://json-schema.org/draft/2020-12/schema");
    }

    [Fact]
    public void ShapesCarryTheirDetails()
    {
        var gaussian = Catalog.Describe("RealVector.GaussianMutator").ToJson();
        var directed = Catalog.Describe("Example.DirectedNudgeMutator").ToJson();
        var range = Catalog.Describe("Example.RangeNudgeMutator").ToJson();
        var pipeline = Catalog.Describe("PipelineOperator").ToJson();

        // The page's shape table quotes these fragments.
        Input(gaussian, "Positions").ShouldBe("""{"key":"Positions","required":true,"nullable":false,"participation":"setting","shape":{"kind":"choice","alternatives":{"Count":{"kind":"integer"},"Fraction":{"kind":"real"}}}}""");
        Input(gaussian, "MutationStrengthAdaptation").ShouldBe("""{"key":"MutationStrengthAdaptation","required":false,"nullable":true,"participation":"child","shape":{"kind":"configuration"},"defaultValue":null}""");
        Input(directed, "Direction").ShouldBe("""{"key":"Direction","required":true,"nullable":false,"participation":"setting","shape":{"kind":"enumeration","choices":["Either","Increase"]}}""");
        directed.ShouldContain("\"isBound\":false");
        Input(range, "Steps").ShouldBe("""{"key":"Steps","required":true,"nullable":false,"participation":"setting","shape":{"kind":"object","fields":{"Maximum":{"kind":"real"},"Minimum":{"kind":"real"}}}}""");
        Input(pipeline, "ChildOperators").ShouldBe("""{"key":"ChildOperators","required":true,"nullable":false,"participation":"child","shape":{"kind":"sequence","element":{"kind":"configuration"}}}""");
    }

    // An input without its help text, which the descriptions page shows.
    private static string Input(string json, string key)
    {
        var input = JsonNode.Parse(json)!["parameters"]!.AsArray().Single(input => input!["key"]!.GetValue<string>() == key)!.AsObject();
        input.Remove("description");
        return input.ToJsonString();
    }
}
