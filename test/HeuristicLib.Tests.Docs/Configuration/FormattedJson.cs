using System.Buffers;
using System.Text;
using System.Text.Json;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration;

/// <summary>Indents compact JSON the way the configuration pages show it.</summary>
/// <remarks>
/// The writers emit compact JSON. The pages show it fully expanded, which Prettier keeps as it is, so the specs compare
/// the indented form with the page's text.
/// </remarks>
internal static class FormattedJson
{
    public static string Indented(string json)
    {
        using var document = JsonDocument.Parse(json);
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, NewLine = "\n" }))
        {
            document.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>The page's text with the line endings of the indented form.</summary>
    public static string Page(string text) => text.ReplaceLineEndings("\n");
}
