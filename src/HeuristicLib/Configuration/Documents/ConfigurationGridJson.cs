using System.Numerics;
using System.Text.Json;
using static HEAL.HeuristicLib.Configuration.ConfigurationJson;
using Dimension = HEAL.HeuristicLib.Configuration.ConfigurationGridDimension;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Reads and writes grid documents without resolving types, references or paths.</summary>
/// <remarks>
/// Values and definitions have the format of <see cref="ConfigurationJson"/>. A grid is a definition or a reference with the
/// field <c>vary</c>.
/// </remarks>
public static class ConfigurationGridJson
{
    private const string Vary = "vary";

    public static string Write(ConfigurationGridDocument document)
    {
        return Format(writer =>
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", document.Version);
            writer.WriteStartArray("grids");
            foreach (var grid in document.Grids)
                WriteGrid(writer, grid);
            writer.WriteEndArray();
            if (document.Definitions.Count > 0)
            {
                writer.WritePropertyName("definitions");
                WriteMap(writer, document.Definitions, WriteValue);
            }
            writer.WriteNumber("repetitions", document.Repetitions);
            if (document.Seed is ulong seed)
            {
                writer.WritePropertyName("seed");
                WriteValue(writer, seed);
            }
            writer.WriteBoolean("shareRandomStreams", document.ShareRandomStreams);
            writer.WriteEndObject();
        });
    }

    private static void WriteGrid(Utf8JsonWriter writer, ConfigurationGrid grid)
    {
        if (grid.Vary.IsEmpty)
        {
            WriteValue(writer, grid.Prototype);
            return;
        }
        writer.WriteStartObject();
        if (grid.Prototype is Value.Reference link)
            writer.WriteString("$ref", JsonOutput.RequireUnicode(link.Id));
        else
            WriteDefinitionFields(writer, (ConfigurationDefinition)grid.Prototype);
        writer.WritePropertyName(Vary);
        if (grid.Vary.Count == 1 && !grid.IsVaryList)
        {
            WriteMap(writer, grid.Vary[0], WriteDimension);
        }
        else
        {
            writer.WriteStartArray();
            foreach (var map in grid.Vary)
                WriteMap(writer, map, WriteDimension);
            writer.WriteEndArray();
        }
        writer.WriteEndObject();
    }

    private static void WriteDimension(Utf8JsonWriter writer, Dimension dimension)
    {
        switch (dimension)
        {
            case Dimension.List list:
                writer.WriteStartArray();
                foreach (var value in list.Values)
                    WriteGrid(writer, value);
                writer.WriteEndArray();
                break;
            case Dimension.Linear linear:
                WriteSequence(writer, "linear", ("start", linear.Start), ("stop", linear.Stop), ("step", linear.Step));
                break;
            case Dimension.Geometric geometric:
                WriteSequence(writer, "geometric", ("start", geometric.Start), ("stop", geometric.Stop), ("factor", geometric.Factor));
                break;
            default:
                throw new JsonException("Unsupported dimension.");
        }
    }

    private static void WriteSequence(Utf8JsonWriter writer, string kind, params (string Name, Value Value)[] operands)
    {
        writer.WriteStartObject();
        writer.WriteStartObject(kind);
        foreach (var (name, value) in operands)
        {
            writer.WritePropertyName(name);
            WriteValue(writer, value);
        }
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    /// <exception cref="JsonException">The text is no grid document. The message starts with a place such as <c>$.grids[0]</c>.</exception>
    public static ConfigurationGridDocument Read(string json)
    {
        using var document = JsonDocument.Parse(JsonOutput.RequireUnicode(json));
        return ReadVersioned(document.RootElement, ReadEnvelope);
    }

    private static ConfigurationGridDocument ReadEnvelope(JsonElement json)
    {
        var fields = Fields(json, Place.Root, "version", "grids", "definitions", "repetitions", "seed", "shareRandomStreams");
        var version = ReadVersion(fields);
        var at = Place.Root.At("grids");
        if (!fields.TryGetValue("grids", out var grids) || grids.ValueKind != JsonValueKind.Array || grids.GetArrayLength() == 0)
            throw Error(at, "Expected a list of at least one grid.");

        return new ConfigurationGridDocument(
            [.. grids.EnumerateArray().Select((grid, i) => ReadGrid(grid, at.At(i)))],
            version)
        {
            Repetitions = fields.TryGetValue("repetitions", out var repetitions)
                ? (int)ReadInteger(repetitions, "repetitions", 1, int.MaxValue)
                : 1,
            Definitions = ReadDefinitions(fields),
            Seed = fields.TryGetValue("seed", out var seed) ? (ulong)ReadInteger(seed, "seed", 0, ulong.MaxValue) : null,
            ShareRandomStreams = !fields.TryGetValue("shareRandomStreams", out var share) || ReadBoolean(share, "shareRandomStreams")
        };
    }

    private static BigInteger ReadInteger(JsonElement element, string field, ulong minimum, ulong maximum)
    {
        var path = Place.Root.At(field);
        return ReadValue(element, path) is Value.Integer integer && integer.Value >= minimum && integer.Value <= maximum
            ? integer.Value
            : throw Error(path, $"Expected an integer from {minimum} to {maximum}.");
    }

    private static bool ReadBoolean(JsonElement element, string field)
    {
        var path = Place.Root.At(field);
        return ReadValue(element, path) is Value.Boolean boolean ? boolean.Value : throw Error(path, "Expected true or false.");
    }

    private static ConfigurationGrid ReadGrid(JsonElement element, Place path)
    {
        var grid = ReadGridValue(element, path);
        return grid.IsConfiguration
            ? grid
            : throw Error(path, "Expected a definition or a reference.");
    }

    private static ConfigurationGrid ReadGridValue(JsonElement element, Place path)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return new ConfigurationGrid(ReadValue(element, path));
        var fields = Fields(element, path);
        // In an object without a type or a reference, the field belongs to structured data.
        if (!(fields.ContainsKey("type") || fields.ContainsKey("$ref")) || !fields.Remove(Vary, out var vary))
            return new ConfigurationGrid(ReadObject(fields, path));

        var at = path.At(Vary);
        if (vary.ValueKind == JsonValueKind.Array && vary.GetArrayLength() == 0)
            throw Error(at, "Expected at least one map.");
        var prototype = ReadObject(fields, path);
        if (vary.ValueKind != JsonValueKind.Array)
            return new ConfigurationGrid(prototype, [ReadDimensions(vary, at)]);
        return new ConfigurationGrid(prototype, [.. vary.EnumerateArray().Select((map, i) => ReadDimensions(map, at.At(i)))])
        {
            IsVaryList = vary.GetArrayLength() == 1
        };
    }

    private static ValueMap<string, Dimension> ReadDimensions(JsonElement element, Place path)
    {
        return ReadMap(Fields(element, path), path, ReadDimension);
    }

    private static Dimension ReadDimension(JsonElement element, Place path)
    {
        if (element.ValueKind == JsonValueKind.Array)
            return new Dimension.List([.. element.EnumerateArray().Select((value, i) => ReadGridValue(value, path.At(i)))]);

        var fields = element.ValueKind == JsonValueKind.Object ? Fields(element, path) : [];
        var kind = fields.Count == 1 ? fields.Keys.Single() : "";
        if (kind is not ("linear" or "geometric"))
            throw Error(path, "Expected a list of values, 'linear' or 'geometric'.");

        var at = path.At(kind);
        var change = kind == "linear" ? "step" : "factor";
        var operands = Fields(fields[kind], at, "start", "stop", change);
        return kind == "linear"
            ? new Dimension.Linear(Operand("start"), Operand("stop"), Operand("step"))
            : new Dimension.Geometric(Operand("start"), Operand("stop"), Operand("factor"));

        Value Operand(string name)
        {
            return operands.TryGetValue(name, out var operand)
                ? ReadValue(operand, at.At(name))
                : throw Error(at.At(name), "Missing field.");
        }
    }
}
