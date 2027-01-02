using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.MachineLearning;

/// <summary>The name of a column, the type of its elements and the shape of the value in one row.</summary>
/// <remarks>Two schemas of category columns are equal only if they list the same categories in the same order.</remarks>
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

        if (dType == DType.Category && shape.Rank != 0)
            throw new ArgumentException($"Column '{name}' must have one category per row, not an array.", nameof(shape));

        Name = name;
        DType = dType;
        Shape = shape;
    }

    /// <summary>Describes a column with one of these categories in each row.</summary>
    /// <param name="name">The name, compared ordinally.</param>
    /// <param name="categories">The names of all categories, at least one.</param>
    /// <remarks>
    /// <c>new ColumnSchema(name, DType.Category)</c> describes a category column without its names. That is enough to read a file
    /// and to match any category column. A formula and a search space need the names.
    /// </remarks>
    /// <exception cref="ArgumentException">There is no category, or a name is empty or stands in the list twice.</exception>
    public ColumnSchema(string name, IReadOnlyList<string> categories)
        : this(name, DType.Category)
    {
        var all = categories.ToValueArray();
        if (FindCategoryProblem($"Column '{name}'", all) is string problem)
            throw new ArgumentException(problem, nameof(categories));

        Categories = all;
    }

    public string Name { get; }

    public DType DType { get; }

    /// <summary>The shape of the value in one row, which is <see cref="Series.ValueShape"/> of a matching series.</summary>
    public ArrayShape Shape { get; }

    /// <summary>The names of all categories. They are empty for other columns and for a category column without its names.</summary>
    public ValueArray<string> Categories { get; }

    /// <summary>Returns this column of a matching table.</summary>
    /// <remarks>A category becomes its position in <see cref="Categories"/>, because another table can number the same categories differently.</remarks>
    internal Series SelectFrom(DataFrame data)
    {
        var series = data[Name];
        return series is CategoricalSeries categorical ? categorical.ToCodes(Categories) : series;
    }

    internal string? FindMismatch(DataFrame data)
    {
        if (!data.TryGet(Name, out var series))
            return $"Column '{Name}' is missing.";
        if (series.DType != DType || series.ValueShape != Shape)
            return $"Column '{Name}' must have {DescribeValue(DType, Shape)}, but has {DescribeValue(series.DType, series.ValueShape)}.";
        if (series is CategoricalSeries categorical && !Categories.IsEmpty
            && categorical.Categories != Categories && categorical.Categories.Except(Categories, StringComparer.Ordinal).FirstOrDefault() is string unknown)
        {
            return $"Column '{Name}' has the unknown category '{unknown}'.";
        }

        return null;
    }

    /// <summary>Returns what is wrong with a list of categories, or <see langword="null"/>.</summary>
    /// <param name="subject">What has the categories, for the start of a sentence.</param>
    /// <param name="categories">The names.</param>
    internal static string? FindCategoryProblem(string subject, ValueArray<string> categories)
    {
        if (categories.IsEmpty)
            return $"{subject} needs at least one category.";
        if (categories.Any(string.IsNullOrWhiteSpace))
            return $"{subject} has an empty category. A category needs a name.";

        var known = new HashSet<string>(StringComparer.Ordinal);
        var duplicate = categories.FirstOrDefault(name => !known.Add(name));
        return duplicate is null ? null : $"{subject} has the category '{duplicate}' more than once.";
    }

    private static string DescribeValue(DType dType, ArrayShape shape) =>
        shape.Rank == 0 ? $"one {dType} per row" : $"a {dType} array of shape {shape} per row";
}
