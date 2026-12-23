using System.Text.Json;
using System.Text.Json.Serialization;
using HEAL.HeuristicLib.Worker;

namespace HEAL.HeuristicLib.Server;

/// <summary>The JSON conventions of the server, which extend those that it shares with the images.</summary>
public static class ServerJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    public static void Configure(JsonSerializerOptions options)
    {
        WorkerJson.Configure(options);
        options.Converters.Add(new ValueArrayConverter<string>());
        options.Converters.Add(new ValueArrayConverter<RunRequest>());
        options.Converters.Add(new LabelsConverter());
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Configure(options);
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }

    private sealed class LabelsConverter : JsonConverter<ValueMap<string, string>>
    {
        public override ValueMap<string, string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var labels = JsonSerializer.Deserialize<Dictionary<string, string?>>(ref reader, options)!;
            return ValueMap.Create([.. labels.Select(label => (label.Key, label.Value ?? throw new JsonException($"The label '{label.Key}' has no text.")))]);
        }

        public override void Write(Utf8JsonWriter writer, ValueMap<string, string> value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var (name, text) in value.OrderBy(label => label.Key, StringComparer.Ordinal))
                writer.WriteString(name, text);
            writer.WriteEndObject();
        }
    }
}
