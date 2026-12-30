using System.Text.Json;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Writes descriptions as JSON, with the inputs in presentation order and the keys of shape maps in ordinal order.</summary>
internal static class ConfigurationDescriptionJson
{
    // Descriptions have a format version of their own, independent of the document format.
    private const int Version = 1;

    public static void Write(Utf8JsonWriter writer, ConfigurationDescription description, ConfigurationSettings conversions, IReadOnlyDictionary<string, Type> types)
    {
        writer.WriteStartObject();
        writer.WriteNumber("version", Version);
        writer.WriteString("id", JsonOutput.RequireUnicode(description.Id));
        WriteText(writer, description.Description);
        writer.WriteBoolean("isBound", description.IsBound);
        writer.WriteStartArray("parameters");
        foreach (var parameter in description.Parameters.Values)
            WriteParameter(writer, parameter, conversions, types);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteParameter(Utf8JsonWriter writer, ParameterDescription parameter, ConfigurationSettings conversions, IReadOnlyDictionary<string, Type> types)
    {
        writer.WriteStartObject();
        writer.WriteString("key", JsonOutput.RequireUnicode(parameter.Name));
        WriteText(writer, parameter.Description);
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
        var known = EncodeDefault(parameter, conversions, types);
        if (known is not null)
        {
            writer.WritePropertyName("defaultValue");
            ConfigurationJson.WriteValue(writer, known);
        }
        writer.WriteEndObject();
    }

    private static void WriteText(Utf8JsonWriter writer, string? text)
    {
        if (text is not null)
            writer.WriteString("description", JsonOutput.RequireUnicode(text));
    }

    /// <summary>Encodes the default of an input, or returns null when it is unknown or a document cannot hold it.</summary>
    /// <remarks>
    /// A document cannot hold a runtime value, a type without a conversion, a value that its conversion rejects, text that has no
    /// JSON form or a child that it cannot restore. A known null default is <see cref="ConfigurationValue.Null"/>.
    /// </remarks>
    internal static ConfigurationValue? EncodeDefault(ParameterDescription parameter, ConfigurationSettings conversions, IReadOnlyDictionary<string, Type> types)
    {
        return Encode(parameter, conversions, types) is ConfigurationValue value && FitsDocument(value) ? value : null;
    }

    private static ConfigurationValue? Encode(ParameterDescription parameter, ConfigurationSettings conversions, IReadOnlyDictionary<string, Type> types)
    {
        if (!parameter.HasKnownDefault || parameter.Shape is ParameterShape.Runtime)
            return null;
        var value = parameter.DefaultValue;
        if (parameter.Participation == ParameterParticipation.Reference)
            return EncodeReferences(value);
        if (parameter.Participation == ParameterParticipation.Child)
            return EncodeChildren(value, parameter.ValueType, conversions, types);
        if (value is not null && parameter.Shape is ParameterShape.Unknown)
            return null;
        try
        {
            return conversions.Encode(value, parameter.ValueType);
        }
        catch (Exception error) when (ConfigurationSettings.IsConversionError(error))
        {
            return null;
        }
    }

    // Text with an unpaired surrogate and a value nested too deeply have no JSON form.
    private static bool FitsDocument(ConfigurationValue value)
    {
        try
        {
            ConfigurationJson.Write(new ConfigurationDocument(new ConfigurationDefinition("Owner", [("Input", value)])));
            return true;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    private static ConfigurationValue? EncodeChildren(object? value, Type slot, ConfigurationSettings conversions, IReadOnlyDictionary<string, Type> types)
    {
        if (value is null)
            return ConfigurationValue.Null;
        var list = value as IReadOnlyList<IConfigurationNode>;
        var identifiers = types.ToDictionary(pair => pair.Value, pair => pair.Key);
        try
        {
            var definitions = new ConfigurationWriter(types, identifiers, conversions).WriteStandalone(list ?? [(IConfigurationNode)value], slot);
            if (definitions is null)
                return null;
            return list is null ? definitions[0] : new ConfigurationValue.Sequence([.. definitions]);
        }
        catch (Exception error) when (ConfigurationReader.IsRejection(error))
        {
            // A child that the constructor built from a placeholder can fail when its settings are read.
            return null;
        }
    }

    // A reference names a definition of a document, and a description has none.
    private static ConfigurationValue? EncodeReferences(object? value)
    {
        return value switch
        {
            null => ConfigurationValue.Null,
            IReadOnlyList<IConfigurationNode> { Count: 0 } => new ConfigurationValue.Sequence([]),
            _ => null
        };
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
                    writer.WriteStringValue(JsonOutput.RequireUnicode(name));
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
            writer.WritePropertyName(JsonOutput.RequireUnicode(key));
            WriteShape(writer, shape);
        }
        writer.WriteEndObject();
    }
}

internal sealed class ConfigurationDescriptionConverter() : JsonOutputConverter<ConfigurationDescription>(static (writer, description) => description.Write(writer));
