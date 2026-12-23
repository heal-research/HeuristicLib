using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HEAL.HeuristicLib.Samples.RestApi;

public enum ColumnType
{
    Integer,
    Real
}

/// <param name="Name">The name of the column, unique within its table.</param>
/// <param name="Type">The type of every value in the column.</param>
/// <param name="Objective">Which direction is better, for a column that holds an objective value.</param>
public sealed record ResultColumn(string Name, ColumnType Type, ObjectiveDirection? Objective = null);

/// <summary>A result that a client can read in one of two kinds. The <c>kind</c> field tells them apart.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ResultTable), "table")]
[JsonDerivedType(typeof(ResultValue), "value")]
public abstract record Result(string Name);

/// <summary>Rows of numbers under typed columns, such as a quality curve.</summary>
public sealed record ResultTable(string Name, ValueArray<ResultColumn> Columns, ValueArray<ValueArray<object>> Rows) : Result(Name);

/// <summary>One item whose <see cref="Type"/> tells a client how to show it. Both values are null until the run has found one.</summary>
public sealed record ResultValue(
    string Name,
    string Type,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] object? Value,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ValueArray<double>? Quality) : Result(Name);

/// <summary>Writes infinities and NaN as the configuration format does, because JSON has no number for them.</summary>
internal sealed class RealConverter : JsonConverter<double>
{
    public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.GetDouble();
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
