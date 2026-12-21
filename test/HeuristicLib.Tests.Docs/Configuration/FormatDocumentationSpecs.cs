using System.Text.Json;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration;

/// <summary>Pins the JSON that the configuration document format page quotes.</summary>
public sealed class FormatDocumentationSpecs
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(NudgeMutator).Assembly);

    private const string SharedDocument = """
        {
          "version": 1,
          "root": {
            "type": "PipelineMutator",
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

    private const string NudgeDescription = """
        {
          "version": 1,
          "id": "Example.NudgeMutator",
          "isBound": true,
          "parameters": [
            {
              "key": "Step",
              "required": true,
              "nullable": false,
              "participation": "setting",
              "shape": {
                "kind": "real"
              }
            },
            {
              "key": "Moves",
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
              "required": false,
              "nullable": false,
              "participation": "setting",
              "shape": {
                "kind": "integer"
              }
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

        var rebuiltShared = Catalog.Build<PipelineMutator<RealVector>>(shared);
        var rebuiltSeparate = Catalog.Build<PipelineMutator<RealVector>>(separate);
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
            "definitions[level65]: exceeds the maximum depth of 64 nested configurations. Flatten the composition, for example by listing its steps in one pipeline.");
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
        return new("PipelineMutator", [("ChildOperators", new ConfigurationValue.Sequence([child]))]);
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

    // The page quotes each diagnostic. Moves is an int and Step a double.
    [Theory]
    [InlineData("""{"Moves":{"$integer":"2147483648"},"Step":0.25}""", "root.Moves", "value does not fit System.Int32.")]
    [InlineData("""{"Step":{"$decimal":"0.25"}}""", "root.Step", "value does not fit System.Double.")]
    [InlineData("""{"Step":9007199254740993}""", "root.Step", "value does not fit System.Double.")]
    [InlineData("""{"Step":null}""", "root.Step", "null is not permitted.")]
    public void AValueThatDoesNotFitItsSettingIsReportedAtItsPath(string parameters, string path, string message)
    {
        var document = ConfigurationJson.Read("""{"version":1,"root":{"type":"Example.NudgeMutator","parameters":""" + parameters + "}}");

        Catalog.CheckBuild<IOperator<Mutation, RealVector>>(document).Diagnostics.ShouldHaveSingleItem()
            .ShouldBe(new ValidationDiagnostic(path, message));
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
            .ShouldBe("definitions[node1].Moves");
        Catalog.CheckBuild<IOperator<Mutation, RealVector>>(separate).Diagnostics.ShouldHaveSingleItem().Path
            .ShouldBe("root.ChildOperators[1].Moves");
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
        document.ValidateReferences().Diagnostics.ShouldHaveSingleItem()
            .ShouldBe(new ValidationDiagnostic("root.Child", "Missing definition 'missing'."));
    }

    [Fact]
    public void ALaterVersionIsKeptButCannotBeBuilt()
    {
        const string json = """{"version":2,"root":{"type":"Example.NudgeMutator","parameters":{"Step":0.25}}}""";

        var document = ConfigurationJson.Read(json);

        document.Version.ShouldBe(2);
        ConfigurationJson.Write(document).ShouldBe(json);
        // The page quotes this diagnostic.
        Catalog.CheckBuild<IOperator<Mutation, RealVector>>(document).Diagnostics.ShouldHaveSingleItem()
            .ShouldBe(new ValidationDiagnostic("version", "Unsupported configuration document version 2."));
    }

    [Fact]
    public void ThePortableDescriptionListsEachInput()
    {
        var json = Catalog.Describe("Example.NudgeMutator").ToPortable().ToJson();

        // The page quotes the description, indented.
        FormattedJson.Indented(json).ShouldBe(FormattedJson.Page(NudgeDescription));
    }

    [Fact]
    public void ShapesCarryTheirDetails()
    {
        var gaussian = Catalog.Describe("RealVector.GaussianMutator").ToPortable().ToJson();
        var directed = Catalog.Describe("Example.DirectedNudgeMutator").ToPortable().ToJson();
        var range = Catalog.Describe("Example.RangeNudgeMutator").ToPortable().ToJson();
        var pipeline = Catalog.Describe("PipelineMutator").ToPortable().ToJson();

        // The page's shape table quotes these fragments.
        gaussian.ShouldContain("""{"key":"Positions","required":true,"nullable":false,"participation":"setting","shape":{"kind":"choice","alternatives":{"Count":{"kind":"integer"},"Fraction":{"kind":"real"}}}}""");
        gaussian.ShouldContain("""{"key":"MutationStrengthAdaptation","required":false,"nullable":true,"participation":"child","shape":{"kind":"configuration"}}""");
        directed.ShouldContain("""{"key":"Direction","required":true,"nullable":false,"participation":"setting","shape":{"kind":"enumeration","choices":["Either","Increase"]}}""");
        directed.ShouldContain("\"isBound\":false");
        range.ShouldContain("""{"key":"Steps","required":true,"nullable":false,"participation":"setting","shape":{"kind":"object","fields":{"Maximum":{"kind":"real"},"Minimum":{"kind":"real"}}}}""");
        pipeline.ShouldContain("""{"key":"ChildOperators","required":true,"nullable":false,"participation":"child","shape":{"kind":"sequence","element":{"kind":"configuration"}}}""");
    }
}
