using System.Buffers;
using System.Text;
using System.Text.Json;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Writes descriptions as JSON, with the inputs in presentation order and the keys of shape maps in ordinal order.</summary>
internal static class ConfigurationDescriptionJson
{
    // Descriptions have a format version of their own, independent of the document format.
    private const int Version = 1;

    public static string Write(ConfigurationDescription description, ConfigurationSettings conversions)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { MaxDepth = 64 }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", Version);
            writer.WriteString("id", ConfigurationJson.RequireUnicode(description.Id));
            writer.WriteBoolean("isBound", description.IsBound);
            writer.WriteStartArray("parameters");
            foreach (var parameter in description.Parameters.Values)
                WriteParameter(writer, parameter, conversions);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WriteParameter(Utf8JsonWriter writer, ParameterDescription parameter, ConfigurationSettings conversions)
    {
        writer.WriteStartObject();
        writer.WriteString("key", ConfigurationJson.RequireUnicode(parameter.Name));
        writer.WriteBoolean("required", parameter.IsRequired);
        writer.WriteBoolean("nullable", parameter.IsNullable);
        writer.WriteString("participation", parameter.Participation switch
        {
            ParameterParticipation.Setting => "setting",
            ParameterParticipation.Child => "child",
            ParameterParticipation.Reference => "reference",
            _ => throw new JsonException("Unsupported parameter participation.")
        });
        writer.WritePropertyName("shape");
        WriteShape(writer, parameter.Shape);
        var known = EncodeDefault(parameter, conversions);
        if (known is not null)
        {
            writer.WritePropertyName("defaultValue");
            ConfigurationJson.WriteValue(writer, known);
        }
        writer.WriteEndObject();
    }

    // Null when the default is unknown, a runtime value or of a type without a conversion. A known null default is ConfigurationValue.Null.
    private static ConfigurationValue? EncodeDefault(ParameterDescription parameter, ConfigurationSettings conversions)
    {
        if (!parameter.HasKnownDefault || parameter.Shape is ParameterShape.Runtime)
            return null;
        var value = parameter.DefaultValue;
        if (value is not null && parameter.Shape is ParameterShape.Unknown)
            return null;
        try
        {
            return conversions.Encode(value, parameter.ValueType);
        }
        catch (Exception error) when (ConfigurationSettings.IsConversionError(error))
        {
            throw new InvalidOperationException($"{parameter.Name}: {error.Message}", error);
        }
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
