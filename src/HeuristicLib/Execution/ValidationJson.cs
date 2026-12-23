using System.Text.Json;

namespace HEAL.HeuristicLib.Execution;

// A client compares codes and segments, so these must be exact. Paths and messages are only shown, so an unpaired
// surrogate in them may be replaced.
internal static class ValidationJson
{
    private const int ReportVersion = 1;

    public static void Write(Utf8JsonWriter writer, ValidationReport report)
    {
        writer.WriteStartObject();
        writer.WriteNumber("version", ReportVersion);
        writer.WriteBoolean("isValid", report.IsValid);
        writer.WriteStartArray("diagnostics");
        foreach (var diagnostic in report.Diagnostics)
            Write(writer, diagnostic);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    public static void Write(Utf8JsonWriter writer, ValidationDiagnostic diagnostic)
    {
        writer.WriteStartObject();
        writer.WriteString("code", JsonOutput.RequireUnicode(diagnostic.Code));
        writer.WritePropertyName("location");
        Write(writer, diagnostic.Location);
        writer.WriteString("path", diagnostic.Path);
        writer.WriteString("message", diagnostic.Message);
        writer.WriteEndObject();
    }

    public static void Write(Utf8JsonWriter writer, ValidationLocation location)
    {
        writer.WriteStartArray();
        foreach (var segment in location.Segments)
            Write(writer, segment);
        writer.WriteEndArray();
    }

    public static void Write(Utf8JsonWriter writer, ValidationSegment segment)
    {
        writer.WriteStartObject();
        switch (segment)
        {
            case ValidationSegment.Name name:
                writer.WriteString("name", JsonOutput.RequireUnicode(name.Value));
                break;
            case ValidationSegment.Index index:
                writer.WriteNumber("index", index.Value);
                break;
            case ValidationSegment.Key key:
                writer.WriteString("key", JsonOutput.RequireUnicode(key.Value));
                break;
            default:
                throw new JsonException("Unsupported location segment.");
        }
        writer.WriteEndObject();
    }
}

internal sealed class ValidationReportConverter() : JsonOutputConverter<ValidationReport>(ValidationJson.Write);

internal sealed class ValidationDiagnosticConverter() : JsonOutputConverter<ValidationDiagnostic>(ValidationJson.Write);

internal sealed class ValidationLocationConverter() : JsonOutputConverter<ValidationLocation>(ValidationJson.Write);

internal sealed class ValidationSegmentConverter() : JsonOutputConverter<ValidationSegment>(ValidationJson.Write);
