using System.Text.Json;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Writes validation reports and compatibility answers as JSON for a client outside .NET.</summary>
/// <remarks>
/// Each format has a version of its own, independent of the formats of documents and descriptions. The JSON is an answer to
/// a client and cannot be read back. <see cref="JsonSerializer"/> writes a report in the same format, also inside a message
/// of the host. It writes a list of matches as the bare array, without the version.
/// </remarks>
public static class ConfigurationJsonExtensions
{
    private const int MatchesVersion = 1;

    extension(ValidationReport report)
    {
        /// <summary>Writes whether the report is valid and its findings in the order in which they were reported.</summary>
        /// <remarks>
        /// <para>
        /// The report reads <c>{"version":1,"isValid":false,"diagnostics":[...]}</c>. Each diagnostic holds its
        /// <c>code</c>, <c>location</c>, <c>path</c> and <c>message</c>.
        /// </para>
        /// <para>
        /// The location lists one object for each segment, <c>{"name":"Mutator"}</c>, <c>{"index":0}</c> or
        /// <c>{"key":"mutation.v2"}</c>. It is empty for the checked configuration itself. The path is the same location
        /// as text for display.
        /// </para>
        /// </remarks>
        /// <exception cref="JsonException">A code or a segment contains an unpaired surrogate.</exception>
        public string ToJson()
        {
            return ConfigurationJson.Format(writer => ValidationJson.Write(writer, report));
        }
    }

    extension(IEnumerable<ConfigurationMatch> matches)
    {
        /// <summary>Writes the decision for each candidate, in the given order.</summary>
        /// <remarks>
        /// The answer reads <c>{"version":1,"matches":[...]}</c>. Each match holds the <c>id</c> of its catalog entry and
        /// its <c>compatibility</c>, which is <c>compatible</c>, <c>conditional</c> or <c>incompatible</c>. Unless it is
        /// compatible, it also holds a <c>reason</c> with a <c>code</c> and a <c>message</c>. The answer omits the
        /// descriptions, which <see cref="ConfigurationDescription.ToJson"/> writes.
        /// </remarks>
        /// <exception cref="JsonException">An identifier or a reason code contains an unpaired surrogate.</exception>
        public string ToJson()
        {
            return ConfigurationJson.Format(writer =>
            {
                writer.WriteStartObject();
                writer.WriteNumber("version", MatchesVersion);
                writer.WriteStartArray("matches");
                foreach (var match in matches)
                    WriteMatch(writer, match);
                writer.WriteEndArray();
                writer.WriteEndObject();
            });
        }
    }

    // A client compares identifiers and codes, so these must be exact. A message is only shown.
    internal static void WriteMatch(Utf8JsonWriter writer, ConfigurationMatch match)
    {
        writer.WriteStartObject();
        writer.WriteString("id", JsonOutput.RequireUnicode(match.Description.Id));
        writer.WriteString("compatibility", match.Compatibility switch
        {
            ConfigurationCompatibility.Compatible => "compatible",
            ConfigurationCompatibility.Conditional => "conditional",
            ConfigurationCompatibility.Incompatible => "incompatible",
            _ => throw new JsonException("Unsupported compatibility.")
        });
        if (match.Reason is not null)
        {
            writer.WriteStartObject("reason");
            writer.WriteString("code", JsonOutput.RequireUnicode(match.Reason.Code));
            writer.WriteString("message", match.Reason.Message);
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }
}

internal sealed class ConfigurationMatchConverter() : JsonOutputConverter<ConfigurationMatch>(ConfigurationJsonExtensions.WriteMatch);
