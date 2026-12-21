using System.Buffers;
using System.Text;
using System.Text.Json;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Catalog metadata that can be inspected without loading the configuration type.</summary>
/// <param name="Id">The stable identifier used in configuration documents.</param>
/// <param name="IsBound">Whether all generic arguments have been resolved.</param>
/// <param name="Parameters">The declared inputs in presentation order.</param>
public sealed record PortableConfigurationDescription(string Id, bool IsBound, ValueArray<PortableParameterDescription> Parameters)
{
    /// <summary>The format version of the exported description.</summary>
    public int Version { get; } = 1;

    /// <summary>Exports the description as JSON with map keys in ordinal order.</summary>
    public string ToJson()
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { MaxDepth = 64 }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", Version);
            writer.WriteString("id", ConfigurationJson.RequireUnicode(Id));
            writer.WriteBoolean("isBound", IsBound);
            writer.WriteStartArray("parameters");
            foreach (var parameter in Parameters)
                WriteParameter(writer, parameter);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WriteParameter(Utf8JsonWriter writer, PortableParameterDescription parameter)
    {
        writer.WriteStartObject();
        writer.WriteString("key", ConfigurationJson.RequireUnicode(parameter.Key));
        writer.WriteBoolean("required", parameter.Required);
        writer.WriteBoolean("nullable", parameter.Nullable);
        writer.WriteString("participation", parameter.Participation switch
        {
            ParameterParticipation.Setting => "setting",
            ParameterParticipation.Child => "child",
            ParameterParticipation.Reference => "reference",
            _ => throw new JsonException("Unsupported parameter participation.")
        });
        writer.WritePropertyName("shape");
        WriteShape(writer, parameter.Shape);
        if (parameter.DefaultValue is not null)
        {
            writer.WritePropertyName("defaultValue");
            ConfigurationJson.WriteValue(writer, parameter.DefaultValue);
        }
        writer.WriteEndObject();
    }

    private static void WriteShape(Utf8JsonWriter writer, ParameterShape shape)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", shape switch
        {
            ParameterShape.Boolean => "boolean",
            ParameterShape.Integer => "integer",
            ParameterShape.Real => "real",
            ParameterShape.Decimal => "decimal",
            ParameterShape.Text => "text",
            ParameterShape.Configuration => "configuration",
            ParameterShape.Choice => "choice",
            ParameterShape.Enumeration => "enumeration",
            ParameterShape.Sequence => "sequence",
            ParameterShape.Object => "object",
            ParameterShape.Unknown => "unknown",
            ParameterShape.Runtime => "runtime",
            _ => throw new JsonException("Unsupported parameter shape.")
        });
        switch (shape)
        {
            case ParameterShape.Choice choice:
                WriteShapes(writer, "alternatives", choice.Alternatives);
                break;
            case ParameterShape.Enumeration enumeration:
                writer.WriteStartArray("choices");
                foreach (var name in enumeration.Choices)
                    writer.WriteStringValue(ConfigurationJson.RequireUnicode(name));
                writer.WriteEndArray();
                break;
            case ParameterShape.Sequence sequence:
                writer.WritePropertyName("element");
                WriteShape(writer, sequence.Element);
                break;
            case ParameterShape.Object obj:
                WriteShapes(writer, "fields", obj.Fields);
                break;
        }
        writer.WriteEndObject();
    }

    private static void WriteShapes(Utf8JsonWriter writer, string name, ValueMap<string, ParameterShape> shapes)
    {
        writer.WriteStartObject(name);
        foreach (var (key, shape) in shapes.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.WritePropertyName(ConfigurationJson.RequireUnicode(key));
            WriteShape(writer, shape);
        }
        writer.WriteEndObject();
    }
}

/// <summary>A document input. A required input can still allow explicit null.</summary>
/// <param name="Key">The case-sensitive document key.</param>
/// <param name="Required">Whether the key must be supplied.</param>
/// <param name="Nullable">Whether the value may be null.</param>
/// <param name="Participation">How the input participates in the configuration graph.</param>
/// <param name="Shape">The accepted value structure.</param>
/// <param name="DefaultValue">An unknown default is omitted from JSON. Use <see cref="ConfigurationValue.Null"/> for a known null.</param>
public sealed record PortableParameterDescription(string Key, bool Required, bool Nullable,
    ParameterParticipation Participation, ParameterShape Shape, ConfigurationValue? DefaultValue);

/// <summary>Distinguishes ordinary settings from children and references in the configuration graph.</summary>
public enum ParameterParticipation
{
    Setting,
    Child,
    Reference
}
