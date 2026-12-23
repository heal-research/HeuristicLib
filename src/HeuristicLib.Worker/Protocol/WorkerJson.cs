using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HEAL.HeuristicLib.Worker;

/// <summary>The JSON conventions that the worker and the server share.</summary>
public static class WorkerJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    public static void Configure(JsonSerializerOptions options)
    {
        // An input without a required field is malformed, instead of arriving with a null.
        options.RespectRequiredConstructorParameters = true;
        options.RespectNullableAnnotations = true;
        options.NumberHandling = JsonNumberHandling.Strict;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.Converters.Add(new RealConverter());

        // The serializer writes a value array by itself but needs help to read one.
        options.Converters.Add(new ValueArrayConverter<ProblemDescription>());
        options.Converters.Add(new ValueArrayConverter<ObjectiveDirection>());
        options.Converters.Add(new ValueArrayConverter<TableDescription>());
        options.Converters.Add(new ValueArrayConverter<ResultColumn>());
        options.Converters.Add(new ValueArrayConverter<JsonElement>());
        options.Converters.Add(new ValueArrayConverter<ValueArray<object>>());
        options.Converters.Add(new ValueArrayConverter<object>());
        options.Converters.Add(new ValueArrayConverter<double>());
        options.Converters.Add(new ValueArrayConverter<WorkerMessage>());
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Configure(options);
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}

/// <summary>Writes infinities and NaN as the configuration format does, because JSON has no number for them.</summary>
internal sealed class RealConverter : JsonConverter<double>
{
    public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            return reader.GetDouble();

        using var document = JsonDocument.ParseValue(ref reader);
        return document.RootElement.TryGetProperty("$real", out var text)
               && double.TryParse(text.GetString(), NumberStyles.Float, NumberFormatInfo.InvariantInfo, out var value)
            ? value
            : throw new JsonException("Expected a number or an object with '$real'.");
    }

    public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
    {
        if (double.IsFinite(value))
        {
            writer.WriteNumberValue(value);
            return;
        }

        writer.WriteStartObject();
        writer.WriteString("$real", value.ToString(NumberFormatInfo.InvariantInfo));
        writer.WriteEndObject();
    }
}

public sealed class ValueArrayConverter<T> : JsonConverter<ValueArray<T>>
{
    public override ValueArray<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return JsonSerializer.Deserialize<ImmutableArray<T>>(ref reader, options);
    }

    public override void Write(Utf8JsonWriter writer, ValueArray<T> value, JsonSerializerOptions options)
    {
        JsonSerializer.Serialize(writer, value.AsImmutableArray(), options);
    }
}
