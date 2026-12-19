using HEAL.HeuristicLib.Configuration;
using System.Numerics;
using System.Text.Json;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class ConfigurationJsonTests
{
    [Fact]
    public void UnknownDefinitionsAndUnresolvedReferencesSurviveInOrdinalKeyOrder()
    {
        var document = ConfigurationJson.Read("""
            {
              "version": 1,
              "root": {
                "type": "future",
                "parameters": {
                  "a": {"type": "nested", "parameters": {}},
                  "Z": [null, true, "text", {"y": 2, "": 1}, {"$ref": "missing"}]
                }
              },
              "definitions": {"b": {"type": "second"}, "A": {"type": "first"}}
            }
            """);

        document.Root.Parameters["a"].ShouldBe(new ConfigurationDefinition("nested"));
        document.Root.Parameters["Z"].ShouldBe(new Value.Sequence([
            Value.Null, true, "text", new Value.Data([("", 1), ("y", 2)]), new Value.Reference("missing")
        ]));
        var json = ConfigurationJson.Write(document);
        json.ShouldBe("""
            {"version":1,"root":{"type":"future","parameters":{"Z":[null,true,"text",{"":1,"y":2},{"$ref":"missing"}],"a":{"type":"nested"}}},"definitions":{"A":{"type":"first"},"b":{"type":"second"}}}
            """);
        ConfigurationJson.Read(json).ShouldBe(document);
    }

    [Fact]
    public void OnlyIntegersOutsideTheSafeRangeNeedATag()
    {
        const long boundary = 1L << 53;
        var numbers = new Value.Sequence([boundary - 1, boundary, boundary + 1, -boundary + 1, -boundary, -boundary - 1]);
        var document = new ConfigurationDocument(new ConfigurationDefinition("T", [("values", numbers)]));
        var json = ConfigurationJson.Write(document);

        json.ShouldContain("""[9007199254740991,{"$integer":"9007199254740992"},{"$integer":"9007199254740993"}""");
        json.ShouldContain("""-9007199254740991,{"$integer":"-9007199254740992"},{"$integer":"-9007199254740993"}]""");
        ConfigurationJson.Read(json).ShouldBe(document);
    }

    [Fact]
    public void NumbersRetainTheirKindsAndPrecision()
    {
        var numbers = new Value.Sequence([
            1, 1.0, new Value.Integer(BigInteger.One << 100), -0.0, double.Epsilon, double.MaxValue,
            double.NaN, double.PositiveInfinity, double.NegativeInfinity, decimal.MaxValue, 0.0000000000000000000000000001m
        ]);
        var document = new ConfigurationDocument(new ConfigurationDefinition("T", [("values", numbers)]));

        var json = ConfigurationJson.Write(document);

        json.ShouldContain("""[1,{"$real":"1"},{"$integer":"1267650600228229401496703205376"},{"$real":"-0"},""");
        json.ShouldContain("""{"$real":"NaN"},{"$real":"Infinity"},{"$real":"-Infinity"}""");
        json.ShouldContain("""{"$decimal":"79228162514264337593543950335"}""");
        ConfigurationJson.Read(json).ShouldBe(document);
    }

    [Theory]
    [InlineData("type")]
    [InlineData("$ref")]
    [InlineData("$data")]
    [InlineData("$real")]
    [InlineData("$integer")]
    [InlineData("$decimal")]
    public void DataWithReservedFieldsIsEscapedAtEachLevel(string key)
    {
        var data = new Value.Data([(key, new Value.Data([(key, "literal")]))]);
        var document = new ConfigurationDocument(new ConfigurationDefinition("T", [(key, data)]));

        var json = ConfigurationJson.Write(document);

        json.ShouldContain("""{"$data":{"KEY":{"$data":{"KEY":"literal"}}}""".Replace("KEY", key));
        ConfigurationJson.Read(json).ShouldBe(document);
    }

    [Theory]
    [InlineData("""{"root":{"type":"T"}}""", "$.version")]
    [InlineData("""{"version":1.0,"root":{"type":"T"}}""", "$.version")]
    [InlineData("""{"version":1}""", "$.root")]
    [InlineData("""{"version":1,"root":{"type":"T"},"extra":1}""", "$.extra")]
    [InlineData("""{"version":1,"root":{"type":"T","type":"U"}}""", "$.root.type")]
    [InlineData("""{"version":1,"root":{"type":" "}}""", "$.root.type")]
    [InlineData("""{"version":1,"root":{"type":"T","parameters":{"":1}}}""", "$.root.parameters")]
    [InlineData("""{"version":1,"root":{"type":"T"},"definitions":{"a":{}}}""", "$.definitions.a.type")]
    [InlineData("""{"version":1,"root":{"type":"T"},"definitions":{" ":{"type":"T"}}}""", "$.definitions")]
    public void InvalidDocumentsIdentifyTheField(string json, string path)
    {
        Should.Throw<JsonException>(() => ConfigurationJson.Read(json)).Path.ShouldBe(path);
    }

    [Theory]
    [InlineData("""{"$ref":" "}""", ".$ref")]
    [InlineData("""{"$ref":"id","type":"T"}""", ".type")]
    [InlineData("""{"type":"T","other":1}""", ".other")]
    [InlineData("""{"$data":[]}""", ".$data")]
    [InlineData("""{"$data":{"x":1,"x":2}}""", ".$data.x")]
    [InlineData("""{"$real":"1e999"}""", ".$real")]
    [InlineData("""{"$integer":"1.0"}""", ".$integer")]
    [InlineData("""{"$decimal":"1,2"}""", ".$decimal")]
    [InlineData("""{"$decimal":"0.00000000000000000000000000001"}""", ".$decimal")]
    [InlineData("""{"$decimal":1}""", ".$decimal")]
    [InlineData("1e999", "")]
    public void MalformedValuesIdentifyTheArrayElementAndField(string value, string suffix)
    {
        var json = """{"version":1,"root":{"type":"T","parameters":{"items":[""" + value + "]}}}";
        Should.Throw<JsonException>(() => ConfigurationJson.Read(json)).Path.ShouldBe("$.root.parameters.items[0]" + suffix);
    }
}
