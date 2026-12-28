using System.Numerics;
using System.Text.Json;
using HEAL.HeuristicLib.Configuration;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class ConfigurationJsonTests
{
    [Fact]
    public void WritingRejectsUnpairedSurrogatesBeforeTheyCanChangeTextOrMergeKeys()
    {
        var text = new ConfigurationDocument(new ConfigurationDefinition("sample", [("Value", "\ud800")]));
        var keys = new ConfigurationDocument(new ConfigurationDefinition("sample", [("\udc00", 1), ("\ufffd", 2)]));
        var valid = new ConfigurationDocument(new ConfigurationDefinition("sample", [("\ufffd", "\U0001f600")]));

        Should.Throw<JsonException>(() => ConfigurationJson.Write(text));
        Should.Throw<JsonException>(() => ConfigurationJson.Write(keys));
        ConfigurationJson.Read(ConfigurationJson.Write(valid)).ShouldBe(valid);
    }

    // JSON can escape half of a surrogate pair, or a caller can pass it as it is. A key names its owner, because it has no text.
    [Theory]
    [InlineData("""{"version":1,"root":{"type":"\uD800"}}""", "$.root.type")]
    [InlineData("""{"version":1,"root":{"type":"T"},"\uD800":1}""", "$")]
    [InlineData("""{"version":1,"root":{"type":"T","parameters":{"\uDC00":1}}}""", "$.root.parameters")]
    [InlineData("""{"version":1,"root":{"type":"T","parameters":{"P":"\uD800"}}}""", "$.root.parameters.P")]
    [InlineData("""{"version":1,"root":{"type":"T","parameters":{"P":{"$real":"\uD800"}}}}""", "$.root.parameters.P.$real")]
    public void ReadingRejectsEscapedUnpairedSurrogates(string json, string path)
    {
        Should.Throw<JsonException>(() => ConfigurationJson.Read(json)).Path.ShouldBe(path);
    }

    [Fact]
    public void ReadingRejectsUnescapedUnpairedSurrogates()
    {
        Should.Throw<JsonException>(() => ConfigurationJson.Read("{\"version\":1,\"root\":{\"type\":\"\ud800\"}}"));
    }

    [Theory]
    [InlineData("""{"version":2,"root":{"type":"T"},"comment":"new"}""")]
    [InlineData("""{"version":2,"root":{"kind":"T"}}""")]
    public void ANewerDocumentThatCannotBeReadIsReportedForItsVersion(string json)
    {
        Should.Throw<JsonException>(() => ConfigurationJson.Read(json)).Message
            .ShouldBe("$.version: The document has format version 2, but this library reads versions up to 1. Update the library to read it.");
    }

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
    [InlineData("""{"$integer":" 1 "}""", ".$integer")]
    [InlineData("""{"$real":" 1.5 "}""", ".$real")]
    [InlineData("""{"$decimal":" 1.5 "}""", ".$decimal")]
    [InlineData("""{"$decimal":"1,2"}""", ".$decimal")]
    [InlineData("""{"$integer":"1\u0000"}""", ".$integer")]
    [InlineData("""{"$real":"1.5\u0000"}""", ".$real")]
    [InlineData("""{"$decimal":"1.5\u0000"}""", ".$decimal")]
    [InlineData("""{"$decimal":"0.00000000000000000000000000001"}""", ".$decimal")]
    [InlineData("""{"$decimal":1}""", ".$decimal")]
    [InlineData("1e999", "")]
    [InlineData("2.4e-324", "")]
    [InlineData("-1e-99999999999999999999", "")]
    [InlineData("""{"$real":"-2.4e-324"}""", ".$real")]
    [InlineData("""{"$real":"1e-99999999999999999999"}""", ".$real")]
    public void MalformedValuesIdentifyTheArrayElementAndField(string value, string suffix)
    {
        var json = Items(value);
        Should.Throw<JsonException>(() => ConfigurationJson.Read(json)).Path.ShouldBe("$.root.parameters.items[0]" + suffix);
    }

    // Reals: a nonzero number at or below half of double.Epsilon would read as zero, so the theory above rejects it. Just above
    // that, the smallest subnormal is read, and a zero keeps its sign whatever its exponent.
    [Theory]
    [InlineData("2.5e-324", double.Epsilon)]
    [InlineData("-0.0e-99999999999999999999", -0.0)]
    [InlineData("""{"$real":"0e-400"}""", 0.0)]
    [InlineData("""{"$real":"-0e99999999999999999999"}""", -0.0)]
    public void ARealThatDoesNotVanishIsRead(string value, double expected)
    {
        ConfigurationJson.Read(Items(value)).Root.Parameters["items"].ShouldBe(new Value.Sequence([new Value.Real(expected)]));
    }

    // A copy of the key for each item would take 200 MB.
    [Theory]
    [InlineData("""{"version":1,"root":{"type":"T","parameters":{"KEY":[ITEMS]}}}""")]
    [InlineData("""{"version":1,"root":{"type":"T"},"definitions":{"KEY":{"type":"T","parameters":{"P":[ITEMS]}}}}""")]
    public void ALongKeyIsNotCopiedForEachValueBelowIt(string json)
    {
        json = json.Replace("KEY", new string('k', 10_000)).Replace("ITEMS", string.Join(',', Enumerable.Repeat(0, 10_000)));
        var before = GC.GetAllocatedBytesForCurrentThread();

        ConfigurationJson.Read(json);

        (GC.GetAllocatedBytesForCurrentThread() - before).ShouldBeLessThan(20_000_000);
    }

    // A copy of the key for each nested list would take 11 MB.
    [Fact]
    public void AnErrorBelowALongKeyCopiesTheKeyOnlyForItsMessage()
    {
        const int lists = 55;
        var key = new string('k', 100_000);
        var json = """{"version":1,"root":{"type":"T","parameters":{"KEY":VALUE}}}""".Replace("KEY", key)
            .Replace("VALUE", new string('[', lists) + "1e999" + new string(']', lists));
        var before = GC.GetAllocatedBytesForCurrentThread();

        var error = Should.Throw<JsonException>(() => ConfigurationJson.Read(json));

        (GC.GetAllocatedBytesForCurrentThread() - before).ShouldBeLessThan(5_000_000);
        error.Path.ShouldBe($"$.root.parameters.{key}{string.Concat(Enumerable.Repeat("[0]", lists))}");
    }

    private static string Items(string value) => """{"version":1,"root":{"type":"T","parameters":{"items":[""" + value + "]}}}";
}
