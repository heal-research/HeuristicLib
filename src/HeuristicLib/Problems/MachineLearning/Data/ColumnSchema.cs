using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.MachineLearning;

/// <summary>The name of a column, the type of its elements and the shape of the value in one row.</summary>
public sealed record ColumnSchema
{
    /// <summary>Describes a column, by default one with a real number in each row.</summary>
    /// <param name="name">The name, compared ordinally.</param>
    /// <param name="dType">The type of a single element.</param>
    /// <param name="shape">The shape of the value in one row, such as <c>[64]</c> for a vector of 64 elements.</param>
    public ColumnSchema(string name, DType dType = DType.Float64, ArrayShape shape = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A column name must not be empty.", nameof(name));

        if (!Enum.IsDefined(dType))
            throw new ArgumentOutOfRangeException(nameof(dType), dType, "Unknown element type.");

        Name = name;
        DType = dType;
        Shape = shape;
    }

    public string Name { get; }

    public DType DType { get; }

    /// <summary>The shape of the value in one row, which is <see cref="Series.ValueShape"/> of a matching series.</summary>
    public ArrayShape Shape { get; }

    internal string? FindMismatch(DataFrame data)
    {
        if (!data.TryGet(Name, out var series))
            return $"Column '{Name}' is missing.";
        if (series.DType != DType || series.ValueShape != Shape)
            return $"Column '{Name}' must have {DescribeValue(DType, Shape)}, but has {DescribeValue(series.DType, series.ValueShape)}.";

        return null;
    }

    private static string DescribeValue(DType dType, ArrayShape shape) =>
        shape.Rank == 0 ? $"one {dType} per row" : $"a {dType} array of shape {shape} per row";
}
