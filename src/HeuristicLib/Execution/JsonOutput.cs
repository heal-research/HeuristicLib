using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HEAL.HeuristicLib.Execution;

internal static class JsonOutput
{
    // Utf8JsonWriter replaces isolated surrogates with U+FFFD, which can even merge distinct keys.
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static string RequireUnicode(string text)
    {
        try
        {
            StrictUtf8.GetByteCount(text);
            return text;
        }
        catch (EncoderFallbackException error)
        {
            throw new JsonException("Configuration text contains an unpaired surrogate.", error);
        }
    }
}

/// <summary>Lets <see cref="JsonSerializer"/> write a type in its own format. The JSON is an answer to a client and cannot be read back.</summary>
internal abstract class JsonOutputConverter<T>(Action<Utf8JsonWriter, T> write) : JsonConverter<T>
{
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException($"{typeToConvert.Name} can be written as JSON but not read.");
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        write(writer, value);
    }
}
