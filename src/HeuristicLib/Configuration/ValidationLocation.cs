using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

namespace HEAL.HeuristicLib;

/// <summary>Where a <see cref="ValidationDiagnostic"/> was found, as the steps that lead there.</summary>
/// <remarks>
/// <para>
/// The checks that walk a configuration graph give locations relative to the configuration they were given, and the empty
/// location is that configuration itself. A finding in a configuration document starts at <c>root</c>, at
/// <c>definitions</c> and the identifier of a named definition, or at a member of the document such as <c>version</c>. A
/// finding of a catalog starts at the identifier of the entry. A finding in a grid document starts at <c>grids</c> and the
/// index of a grid, and a varied setting continues with <c>vary</c> and its path as a key. A location can name an input that
/// is missing or that no configuration declares, so it need not identify an editable parameter.
/// </para>
/// <para>
/// Read <see cref="Segments"/> to follow a location, and use <see cref="ToString"/> to show it. A key keeps its exact
/// characters in its segment, whatever punctuation it contains.
/// </para>
/// </remarks>
[JsonConverter(typeof(ValidationLocationConverter))]
public sealed record ValidationLocation(ValueArray<ValidationSegment> Segments)
{
    internal static ValidationLocation Empty { get; } = new([]);

    /// <summary>The location for display, such as <c>root.Mutator.ChildOperators[0]</c> or <c>definitions["mutation.v2"].MutationStrength</c>.</summary>
    /// <remarks>
    /// Names are separated by dots, an index stands in brackets and a key stands in brackets and quotes. Quotes and
    /// backslashes in a key are escaped with a backslash and control characters as <c>\uXXXX</c>. A name that is not an
    /// identifier, such as an unknown input of a document, is quoted in the same way. The empty location reads as the
    /// empty string.
    /// </remarks>
    public override string ToString()
    {
        return Format(Segments);
    }

    internal ValidationLocation Then(string name) => Append(new ValidationSegment.Name(name));

    /// <summary>Continues with a location that is relative to the one this location reaches.</summary>
    internal ValidationLocation Then(ValidationLocation relative)
    {
        return relative.Segments.Count == 0 ? this : new([.. Segments, .. relative.Segments]);
    }

    internal ValidationLocation At(int index) => Append(new ValidationSegment.Index(index));

    internal ValidationLocation AtKey(string key) => Append(new ValidationSegment.Key(key));

    internal bool StartsWith(ValidationLocation start)
    {
        return Segments.Take(start.Segments.Count).SequenceEqual(start.Segments);
    }

    /// <summary>The place that holds this one.</summary>
    internal ValidationLocation Parent => new([.. Segments.SkipLast(1)]);

    /// <summary>The same place below another start.</summary>
    internal ValidationLocation Rebase(ValidationLocation from, ValidationLocation to)
    {
        return new([.. to.Segments, .. Segments.Skip(from.Segments.Count)]);
    }

    private ValidationLocation Append(ValidationSegment segment) => new([.. Segments, segment]);

    private static string Format(ValueArray<ValidationSegment> segments)
    {
        var text = new StringBuilder();
        foreach (var segment in segments)
        {
            switch (segment)
            {
                case ValidationSegment.Name name:
                    if (text.Length > 0)
                        text.Append('.');
                    if (ParameterNames.IsValid(name.Value))
                        text.Append(name.Value);
                    else
                        Quote(text, name.Value);
                    break;
                case ValidationSegment.Index index:
                    text.Append(CultureInfo.InvariantCulture, $"[{index.Value}]");
                    break;
                case ValidationSegment.Key key:
                    text.Append('[');
                    Quote(text, key.Value);
                    text.Append(']');
                    break;
            }
        }
        return text.ToString();
    }

    private static void Quote(StringBuilder text, string value)
    {
        text.Append('"');
        foreach (var character in value)
        {
            if (character is '"' or '\\')
                text.Append('\\').Append(character);
            else if (char.IsControl(character))
                text.Append(CultureInfo.InvariantCulture, $"\\u{(int)character:x4}");
            else
                text.Append(character);
        }
        text.Append('"');
    }
}

/// <summary>One step of a <see cref="ValidationLocation"/>: a name, a list index or a key.</summary>
[JsonConverter(typeof(ValidationSegmentConverter))]
public abstract record ValidationSegment
{
    private protected ValidationSegment() { }

    /// <summary>A parameter, an input of a document or a member of the document, such as <c>Mutator</c> or <c>root</c>.</summary>
    public sealed record Name(string Value) : ValidationSegment;

    /// <summary>A zero-based position in a list, such as the second child of <c>ChildOperators</c>.</summary>
    public sealed record Index(int Value) : ValidationSegment
    {
        /// <exception cref="ArgumentOutOfRangeException">The index is negative.</exception>
        public int Value { get; } = Value >= 0 ? Value : throw new ArgumentOutOfRangeException(nameof(Value), Value, "An index is not negative.");
    }

    /// <summary>An identifier or a key of a map, such as the identifier of a named definition or a field of structured data.</summary>
    public sealed record Key(string Value) : ValidationSegment;
}
