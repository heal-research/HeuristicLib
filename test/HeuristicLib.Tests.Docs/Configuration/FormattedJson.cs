using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration;

// Indents compact JSON the way the configuration pages show it.
// The writers emit compact JSON. The pages show it fully expanded, which Prettier keeps as it is, so the specs compare
// the indented form with the page's text. The pages show characters such as backticks without their JSON escapes.
internal static class FormattedJson
{
    public static string Indented(string json)
    {
        using var document = JsonDocument.Parse(json);
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            document.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    // The page's text with the line endings of the indented form.
    public static string Page(string text) => text.ReplaceLineEndings("\n");
}
