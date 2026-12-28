using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Reads and writes configuration documents without resolving types or references.</summary>
/// <remarks><see cref="JsonSerializer"/> uses the same format for a <see cref="ConfigurationDocument"/>, also inside a message of the host.</remarks>
public static class ConfigurationJson
{
    public static string Write(ConfigurationDocument document)
    {
        return Format(writer => WriteDocument(writer, document));
    }

    internal static void WriteDocument(Utf8JsonWriter writer, ConfigurationDocument document)
    {
        writer.WriteStartObject();
        writer.WriteNumber("version", document.Version);
        writer.WritePropertyName("root");
        WriteValue(writer, document.Root);
        if (document.Definitions.Count > 0)
        {
            writer.WritePropertyName("definitions");
            WriteMap(writer, document.Definitions);
        }
        writer.WriteEndObject();
    }

    // Every JSON format of the configuration system shares these writer options.
    internal static string Format(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { MaxDepth = 64 }))
        {
            write(writer);
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WriteMap<T>(Utf8JsonWriter writer, ValueMap<string, T> map) where T : Value
    {
        WriteMap(writer, map, WriteValue);
    }

    internal static void WriteMap<T>(Utf8JsonWriter writer, ValueMap<string, T> map, Action<Utf8JsonWriter, T> write)
    {
        writer.WriteStartObject();
        foreach (var (key, value) in map.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.WritePropertyName(JsonOutput.RequireUnicode(key));
            write(writer, value);
        }
        writer.WriteEndObject();
    }

    internal static void WriteDefinitionFields(Utf8JsonWriter writer, ConfigurationDefinition definition)
    {
        writer.WriteString("type", JsonOutput.RequireUnicode(definition.Type));
        if (definition.Parameters.Count > 0)
        {
            writer.WritePropertyName("parameters");
            WriteMap(writer, definition.Parameters);
        }
    }

    internal static void WriteValue(Utf8JsonWriter writer, Value value)
    {
        switch (value)
        {
            case ConfigurationDefinition definition:
                writer.WriteStartObject();
                WriteDefinitionFields(writer, definition);
                writer.WriteEndObject();
                break;
            case Value.Data data when data.Fields.Any(pair => IsReserved(pair.Key)):
                writer.WriteStartObject();
                writer.WritePropertyName("$data");
                WriteMap(writer, data.Fields);
                writer.WriteEndObject();
                break;
            case Value.Data data:
                WriteMap(writer, data.Fields);
                break;
            case Value.Sequence sequence:
                writer.WriteStartArray();
                foreach (var item in sequence.Items)
                {
                    WriteValue(writer, item);
                }
                writer.WriteEndArray();
                break;
            case Value.Reference reference:
                WriteTag(writer, "$ref", JsonOutput.RequireUnicode(reference.Id));
                break;
            case Value.Boolean boolean:
                writer.WriteBooleanValue(boolean.Value);
                break;
            case Value.Text text:
                writer.WriteStringValue(JsonOutput.RequireUnicode(text.Value));
                break;
            case Value.Integer integer:
                // JSON clients using binary64 numbers cannot distinguish all integers above this boundary.
                if (BigInteger.Abs(integer.Value) <= 9_007_199_254_740_991L)
                    writer.WriteNumberValue((long)integer.Value);
                else
                    WriteTag(writer, "$integer", integer.Value.ToString(CultureInfo.InvariantCulture));
                break;
            case Value.Real real:
                // An integral real can select a fraction where the same integer selects a count.
                if (double.IsInteger(real.Value) || !double.IsFinite(real.Value))
                    WriteTag(writer, "$real", real.Value.ToString("R", CultureInfo.InvariantCulture));
                else
                    writer.WriteNumberValue(real.Value);
                break;
            case Value.DecimalNumber numberValue:
                WriteTag(writer, "$decimal", numberValue.Value.ToString(CultureInfo.InvariantCulture));
                break;
            case var _ when value == Value.Null:
                writer.WriteNullValue();
                break;
            default:
                throw new JsonException("Unsupported configuration value.");
        }
    }

    private static void WriteTag(Utf8JsonWriter writer, string tag, string value)
    {
        writer.WriteStartObject();
        writer.WriteString(tag, value);
        writer.WriteEndObject();
    }

    public static ConfigurationDocument Read(string json)
    {
        using var document = JsonDocument.Parse(JsonOutput.RequireUnicode(json));
        return ReadDocument(document.RootElement);
    }

    internal static ConfigurationDocument ReadDocument(JsonElement json) => ReadVersioned(json, ReadEnvelope);

    /// <summary>Reads an object with a version, and blames a later version for what cannot be read.</summary>
    internal static T ReadVersioned<T>(JsonElement json, Func<JsonElement, T> read)
    {
        try
        {
            return read(json);
        }
        catch (JsonException error) when (NewerVersion(json) is int version)
        {
            // What this library cannot read is probably part of the newer format.
            throw Error(Place.Root.At("version"), ConfigurationDocument.NewerVersion(version), error);
        }
    }

    private static int? NewerVersion(JsonElement json)
    {
        return json.ValueKind == JsonValueKind.Object && json.TryGetProperty("version", out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var version) && version > ConfigurationDocument.CurrentVersion ? version : null;
    }

    private static ConfigurationDocument ReadEnvelope(JsonElement json)
    {
        var fields = Fields(json, Place.Root, "version", "root", "definitions");
        var version = ReadVersion(fields);
        if (!fields.TryGetValue("root", out var root))
        {
            throw Error(Place.Root.At("root"), "Missing root definition.");
        }
        return new ConfigurationDocument(ReadDefinition(root, Place.Root.At("root")), ReadDefinitions(fields), version);
    }

    internal static int ReadVersion(Dictionary<string, JsonElement> fields)
    {
        return fields.TryGetValue("version", out var version) && version.ValueKind == JsonValueKind.Number
            && version.TryGetInt32(out var number) && number >= 1
                ? number
                : throw Error(Place.Root.At("version"), "Expected a positive integer version.");
    }

    internal static ValueMap<string, ConfigurationDefinition> ReadDefinitions(Dictionary<string, JsonElement> fields)
    {
        var path = Place.Root.At("definitions");
        return fields.TryGetValue("definitions", out var definitions)
            ? ReadMap(Fields(definitions, path), path, ReadDefinition)
            : default;
    }

    private static ConfigurationDefinition ReadDefinition(JsonElement element, Place path)
    {
        return ReadDefinitionFields(Fields(element, path), path);
    }

    private static ConfigurationDefinition ReadDefinitionFields(Dictionary<string, JsonElement> fields, Place path)
    {
        var unexpected = fields.Keys.FirstOrDefault(key => key is not ("type" or "parameters"));
        if (unexpected is not null)
        {
            throw Error(path.At(unexpected), "Unexpected definition field.");
        }
        if (!fields.TryGetValue("type", out var type))
        {
            throw Error(path.At("type"), "Missing definition type.");
        }
        var parametersPath = path.At("parameters");
        return new ConfigurationDefinition(Name(type, path.At("type")),
            fields.TryGetValue("parameters", out var parameters)
                ? ReadMap(Fields(parameters, parametersPath), parametersPath, ReadValue)
                : default);
    }

    internal static Value ReadValue(JsonElement element, Place path)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Null:
                return Value.Null;
            case JsonValueKind.True or JsonValueKind.False:
                return new Value.Boolean(element.GetBoolean());
            case JsonValueKind.String:
                return new Value.Text(Decode(element.GetString, path));
            case JsonValueKind.Number:
                var raw = element.GetRawText();
                if (!IsReal(raw))
                {
                    return new Value.Integer(BigInteger.Parse(raw, CultureInfo.InvariantCulture));
                }
                return element.TryGetDouble(out var real) && double.IsFinite(real) && !Vanishes(raw, real)
                    ? new Value.Real(real)
                    : throw Error(path, "Expected a finite real number that does not round to zero.");
            case JsonValueKind.Array:
                return new Value.Sequence([.. element.EnumerateArray()
                    .Select((item, i) => ReadValue(item, path.At(i)))]);
            default:
                return ReadObject(Fields(element, path), path);
        }
    }

    private static bool IsReal(string number)
    {
        return number.AsSpan().IndexOfAny('.', 'e', 'E') >= 0;
    }

    // Parsing rounds a nonzero number too small for a double to zero. A nonzero digit before the exponent reveals it.
    private static bool Vanishes(string number, double value)
    {
        var exponent = number.AsSpan().IndexOfAny('e', 'E');
        return value == 0 && number.AsSpan(0, exponent < 0 ? number.Length : exponent).IndexOfAnyInRange('1', '9') >= 0;
    }

    /// <summary>The keys that make an object a definition or a tagged value.</summary>
    internal static readonly ImmutableArray<string> ReservedKeys = ["type", "$ref", "$real", "$integer", "$decimal", "$data"];

    private static bool IsReserved(string key) => ReservedKeys.Contains(key);

    internal static Value ReadObject(Dictionary<string, JsonElement> fields, Place path)
    {
        var tag = fields.Keys.FirstOrDefault(IsReserved);
        if (tag is null)
        {
            return new Value.Data(ReadMap(fields, path, ReadValue, allowBlank: true));
        }
        if (tag == "type")
        {
            return ReadDefinitionFields(fields, path);
        }
        if (fields.Count != 1)
        {
            throw Error(path.At(fields.Keys.First(key => key != tag)), $"Unexpected field alongside {tag}.");
        }
        var element = fields[tag];
        var location = path.At(tag);
        if (tag == "$data")
        {
            return new Value.Data(ReadMap(Fields(element, location), location, ReadValue, allowBlank: true));
        }
        const NumberStyles real = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;
        var text = Name(element, location);
        // Number parsing tolerates trailing NUL characters.
        if (tag != "$ref" && text.Contains('\0'))
        {
            throw Error(location, $"Invalid {tag} value.");
        }
        return tag switch
        {
            "$ref" => new Value.Reference(text),
            "$real" when double.TryParse(text, real, CultureInfo.InvariantCulture, out var number)
                && (double.IsFinite(number) ? !Vanishes(text, number) : text is "NaN" or "Infinity" or "-Infinity") => new Value.Real(number),
            "$integer" when BigInteger.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer)
                => new Value.Integer(integer),
            "$decimal" => ReadDecimal(text, location),
            _ => throw Error(location, $"Invalid {tag} value.")
        };
    }

    private static Value.DecimalNumber ReadDecimal(string text, Place path)
    {
        const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        // TryParse can round excess fractional digits. Only trailing zeroes can be dropped losslessly.
        var point = text.IndexOf('.');
        if (!decimal.TryParse(text, style, CultureInfo.InvariantCulture, out var number)
            || (point >= 0 && text.TrimEnd('0').Length - point - 1 > number.Scale))
        {
            throw Error(path, "Invalid or inexact decimal number.");
        }
        return new Value.DecimalNumber(number);
    }

    internal static Dictionary<string, JsonElement> Fields(JsonElement element, Place path, params string[] allowed)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw Error(path, "Expected an object.");
        }
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var name = Decode(() => property.Name, path);
            if (allowed.Length > 0 && !allowed.Contains(name))
            {
                throw Error(path.At(name), "Unexpected document field.");
            }
            if (!fields.TryAdd(name, property.Value))
            {
                throw Error(path.At(name), "Duplicate field.");
            }
        }
        return fields;
    }

    internal static ValueMap<string, T> ReadMap<T>(
        Dictionary<string, JsonElement> fields, Place path, Func<JsonElement, Place, T> read, bool allowBlank = false)
    {
        ValueMap<string, T> result = default;
        foreach (var (key, element) in fields)
        {
            if (!allowBlank && string.IsNullOrWhiteSpace(key))
            {
                throw Error(path, "Expected a nonblank key.");
            }
            result = result.SetItem(key, read(element, path.At(key)));
        }
        return result;
    }

    private static string Name(JsonElement element, Place path)
    {
        var text = element.ValueKind == JsonValueKind.String ? Decode(element.GetString, path) : null;
        return string.IsNullOrWhiteSpace(text) ? throw Error(path, "Expected a nonblank string.") : text;
    }

    // A parsed document accepts an escaped unpaired surrogate until its text is read.
    private static string Decode(Func<string?> read, Place path)
    {
        try
        {
            return read()!;
        }
        catch (InvalidOperationException)
        {
            throw Error(path, "Text contains an unpaired surrogate.");
        }
    }

    internal static JsonException Error(Place path, string message, Exception? cause = null)
    {
        var text = path.ToString();
        return new JsonException($"{text}: {message}", text, null, null, cause);
    }

    /// <summary>Where a value is, which only an error spells out. Otherwise, each value below a long key would copy the key.</summary>
    internal sealed class Place(string step, Place? parent = null)
    {
        private readonly string step = step;
        private readonly Place? parent = parent;

        public static Place Root { get; } = new("$");

        public Place At(string field) => new($".{field}", this);

        public Place At(int item) => new($"[{item}]", this);

        public override string ToString()
        {
            var steps = new Stack<string>();
            for (var place = this; place is not null; place = place.parent)
                steps.Push(place.step);

            return string.Concat(steps);
        }
    }
}

internal sealed class ConfigurationDocumentConverter : JsonConverter<ConfigurationDocument>
{
    public override ConfigurationDocument Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return ConfigurationJson.ReadDocument(document.RootElement);
    }

    public override void Write(Utf8JsonWriter writer, ConfigurationDocument value, JsonSerializerOptions options)
    {
        ConfigurationJson.WriteDocument(writer, value);
    }
}
