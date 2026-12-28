using System.Text.Json;
using HEAL.HeuristicLib.Configuration;
using Dimension = HEAL.HeuristicLib.Configuration.ConfigurationGridDimension;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class ConfigurationGridJsonTests
{
    private const string Complete = """
        {
          "shareRandomStreams": false,
          "seed": { "$integer": "18446744073709551615" },
          "repetitions": 3,
          "grids": [
            {
              "vary": {
                "b": [1, 1.5, null, "text", { "vary": 1, "x": 2 }, { "$ref": "shared" }],
                "a": [{ "vary": { "x": { "linear": { "step": 1, "stop": 3, "start": 1 } } }, "type": "inner", "parameters": { "y": 1 } }],
                "c": { "geometric": { "start": 0.1, "stop": 100, "factor": 10 } }
              },
              "type": "outer"
            },
            { "$ref": "shared", "vary": [{ "x": [1], "y": [2] }, {}] },
            { "type": "plain" }
          ],
          "definitions": { "shared": { "type": "inner" } },
          "version": 1
        }
        """;

    private static readonly ConfigurationGridDocument Document = new(
    [
        new(new ConfigurationDefinition("outer"),
        [[
            ("a", new Dimension.List([new(new ConfigurationDefinition("inner", [("y", 1)]), [[("x", new Dimension.Linear(1, 3, 1))]])])),
            ("b", new Dimension.List([new(1), new(1.5), new(Value.Null), new("text"), new(new Value.Data([("vary", 1), ("x", 2)])),
                new(new Value.Reference("shared"))])),
            ("c", new Dimension.Geometric(0.1, 100, 10))
        ]]),
        new(new Value.Reference("shared"), [[("x", new Dimension.List([new(1)])), ("y", new Dimension.List([new(2)]))], []]),
        new(new ConfigurationDefinition("plain"))
    ])
    {
        Repetitions = 3,
        Definitions = [("shared", new ConfigurationDefinition("inner"))],
        Seed = ulong.MaxValue,
        ShareRandomStreams = false
    };

    [Fact]
    public void ReadingKeepsEveryPart()
    {
        ConfigurationGridJson.Read(Complete).ShouldBe(Document);
    }

    [Fact]
    public void WritingSortsPropertiesAndCanBeReadBack()
    {
        var json = ConfigurationGridJson.Write(Document);

        json.ShouldBe("""
            {"version":1,"grids":[
            {"type":"outer","vary":{
            "a":[{"type":"inner","parameters":{"y":1},"vary":{"x":{"linear":{"start":1,"stop":3,"step":1}}}}],
            "b":[1,1.5,null,"text",{"vary":1,"x":2},{"$ref":"shared"}],
            "c":{"geometric":{"start":0.1,"stop":100,"factor":10}}}},
            {"$ref":"shared","vary":[{"x":[1],"y":[2]},{}]},
            {"type":"plain"}],
            "definitions":{"shared":{"type":"inner"}},
            "repetitions":3,"seed":{"$integer":"18446744073709551615"},"shareRandomStreams":false}
            """.ReplaceLineEndings(""));
        ConfigurationGridJson.Read(json).ShouldBe(Document);
    }

    [Fact]
    public void OmittedFieldsTakeTheDefaultsOfAnExperiment()
    {
        var document = ConfigurationGridJson.Read("""{"version":1,"grids":[{"type":"T"}]}""");

        document.Repetitions.ShouldBe(1);
        document.Seed.ShouldBeNull();
        document.ShareRandomStreams.ShouldBeTrue();
        document.ShouldBe(new ConfigurationGridDocument([new(new ConfigurationDefinition("T"))]));
    }

    // A list with one map keeps its form, because the locations of its settings contain the index.
    [Theory]
    [InlineData("""{"X":[1]}""")]
    [InlineData("""[{"X":[1]}]""")]
    public void OneMapKeepsItsForm(string vary)
    {
        var document = ConfigurationGridJson.Read($$"""{"version":1,"grids":[{"type":"T","vary":{{vary}} }]}""");

        ConfigurationGridJson.Write(document).ShouldContain($"\"vary\":{vary}}}]");
        document.Grids[0].Vary.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("18446744073709551615", ulong.MaxValue)]
    public void APlainSeedCanHaveAnyUnsignedValue(string seed, ulong expected)
    {
        ConfigurationGridJson.Read($$"""{"version":1,"grids":[{"type":"T"}],"seed":{{seed}} }""").Seed.ShouldBe(expected);
    }

    // An explicitly empty map keeps the prototype. It is not the same record as a prototype without a grid.
    [Fact]
    public void AnEmptyMapSurvives()
    {
        var document = new ConfigurationGridDocument([new(new ConfigurationDefinition("T"), [[]])]);

        ConfigurationGridJson.Read(ConfigurationGridJson.Write(document)).ShouldBe(document);
    }

    [Theory]
    [InlineData("""{"version":1}""", "$.grids", "Expected a list of at least one grid.")]
    [InlineData("""{"version":1,"grids":[]}""", "$.grids", "Expected a list of at least one grid.")]
    [InlineData("""{"version":0,"grids":[{"type":"T"}]}""", "$.version", "Expected a positive integer version.")]
    [InlineData("""{"version":1,"grids":[{"type":"T"}],"root":1}""", "$.root", "Unexpected document field.")]
    [InlineData("""{"version":1,"grids":[1]}""", "$.grids[0]", "Expected a definition or a reference.")]
    [InlineData("""{"version":1,"grids":[{"vary":{}}]}""", "$.grids[0]", "Expected a definition or a reference.")]
    [InlineData("""{"version":1,"grids":[{"type":"T","vary":[]}]}""", "$.grids[0].vary", "Expected at least one map.")]
    [InlineData("""{"version":1,"grids":[{"type":"T","vary":1}]}""", "$.grids[0].vary", "Expected an object.")]
    [InlineData("""{"version":1,"grids":[{"type":"T","vary":[1]}]}""", "$.grids[0].vary[0]", "Expected an object.")]
    [InlineData("""{"version":1,"grids":[{"type":"T","vary":{"":[1]}}]}""", "$.grids[0].vary", "Expected a nonblank key.")]
    [InlineData("""{"version":1,"grids":[{"type":"T","vary":{"P":1}}]}""",
        "$.grids[0].vary.P", "Expected a list of values, 'linear' or 'geometric'.")]
    [InlineData("""{"version":1,"grids":[{"type":"T","vary":{"P":{"values":[1]}}}]}""",
        "$.grids[0].vary.P", "Expected a list of values, 'linear' or 'geometric'.")]
    [InlineData("""{"version":1,"grids":[{"type":"T","vary":{"P":{"linear":{"start":1,"stop":2}}}}]}""",
        "$.grids[0].vary.P.linear.step", "Missing field.")]
    [InlineData("""{"version":1,"grids":[{"type":"T","vary":{"P":{"linear":{"factor":1}}}}]}""",
        "$.grids[0].vary.P.linear.factor", "Unexpected document field.")]
    [InlineData("""{"version":1,"grids":[{"type":"T","parameters":{"P":{"type":"S","vary":{}}}}]}""",
        "$.grids[0].parameters.P.vary", "Unexpected definition field.")]
    [InlineData("""{"version":1,"grids":[{"type":"T"}],"repetitions":0}""", "$.repetitions", "Expected an integer from 1 to 2147483647.")]
    [InlineData("""{"version":1,"grids":[{"type":"T"}],"repetitions":2.0}""", "$.repetitions", "Expected an integer from 1 to 2147483647.")]
    [InlineData("""{"version":1,"grids":[{"type":"T"}],"seed":-1}""", "$.seed", "Expected an integer from 0 to 18446744073709551615.")]
    [InlineData("""{"version":1,"grids":[{"type":"T"}],"seed":18446744073709551616}""",
        "$.seed", "Expected an integer from 0 to 18446744073709551615.")]
    [InlineData("""{"version":1,"grids":[{"type":"T"}],"shareRandomStreams":1}""", "$.shareRandomStreams", "Expected true or false.")]
    public void ReadingNamesThePlaceOfAMistake(string json, string path, string message)
    {
        var error = Should.Throw<JsonException>(() => ConfigurationGridJson.Read(json));

        error.Path.ShouldBe(path);
        error.Message.ShouldBe($"{path}: {message}");
    }

    [Fact]
    public void ALaterVersionIsBlamedForWhatCannotBeRead()
    {
        const string json = """{"version":2,"grids":[{"type":"T"}],"sampler":"halton"}""";

        Should.Throw<JsonException>(() => ConfigurationGridJson.Read(json)).Message.ShouldBe(
            "$.version: The document has format version 2, but this library reads versions up to 1. Update the library to read it.");
    }

    [Fact]
    public void ADocumentThatCannotBeWrittenCannotBeCreated()
    {
        Should.Throw<ArgumentException>(() => new ConfigurationGrid(1, [[]]));
        Should.Throw<ArgumentException>(() => new ConfigurationGridDocument([]));
        Should.Throw<ArgumentException>(() => Document with { Definitions = [(" ", new ConfigurationDefinition("T"))] });
        Should.Throw<ArgumentException>(() => new ConfigurationGridDocument([new("T")]));
        Should.Throw<ArgumentException>(() => new ConfigurationGrid(new ConfigurationDefinition("T"),
            [[(" ", new Dimension.List([new(1)]))]]));
        Should.Throw<ArgumentOutOfRangeException>(() => new ConfigurationGridDocument([new(new ConfigurationDefinition("T"))], version: 0));
        Should.Throw<ArgumentOutOfRangeException>(() => Document with { Repetitions = 0 });
    }
}
