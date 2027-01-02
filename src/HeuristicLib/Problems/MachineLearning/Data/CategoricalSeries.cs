using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.MachineLearning;

/// <summary>A named column with one of a fixed list of categories in each row, such as the machine that produced a part.</summary>
/// <remarks>
/// Formulas read it with one number or one calculation for each category. Names are compared ordinally, and their order means
/// nothing. The column keeps all of its categories, also those without a row.
/// </remarks>
public sealed class CategoricalSeries : Series
{
    private readonly int[] codes;

    /// <summary>Creates a column from the category in each row.</summary>
    /// <param name="name">The name of the column.</param>
    /// <param name="values">The category in each row.</param>
    /// <param name="categories">
    /// All categories in the order of <see cref="Categories"/>. Without them, these are the different values in ordinal order.
    /// </param>
    /// <exception cref="ArgumentException">
    /// A category is empty or stands in the list twice, or a value is not in the list.
    /// </exception>
    public CategoricalSeries(string name, IEnumerable<string> values, IReadOnlyList<string>? categories = null)
        : this(name, values.ToValueArray(), categories)
    {
    }

    private CategoricalSeries(string name, ValueArray<string> values, IReadOnlyList<string>? categories)
        : base(name, values.Count, DType.Category, valueShape: default)
    {
        Categories = categories?.ToValueArray() ?? values.ToHashSet(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToValueArray();
        if (!Categories.IsEmpty && ColumnSchema.FindCategoryProblem($"Column '{name}'", Categories) is string problem)
            throw new ArgumentException(problem, categories is null ? nameof(values) : nameof(categories));

        var codeByCategory = Categories.Index().ToDictionary(entry => entry.Item, entry => entry.Index, StringComparer.Ordinal);
        codes = new int[values.Count];
        for (var row = 0; row < codes.Length; row++)
        {
            if (!codeByCategory.TryGetValue(values[row], out codes[row]))
                throw new ArgumentException($"Value '{values[row]}' in row {row} is not a category of column '{name}'.", nameof(values));
        }
    }

    private CategoricalSeries(string name, ValueArray<string> categories, int[] codes)
        : base(name, codes.Length, DType.Category, valueShape: default)
    {
        Categories = categories;
        this.codes = codes;
    }

    /// <summary>The names of all categories.</summary>
    public ValueArray<string> Categories { get; }

    /// <summary>The position in <see cref="Categories"/> for each row.</summary>
    /// <remarks>Another table can number the same categories differently.</remarks>
    public ReadOnlyMemory<int> Codes => codes;

    /// <summary>Returns the name of the category in one row.</summary>
    public string GetCategory(int row) => Categories[codes[CheckRow(row)]];

    /// <summary>Returns the position in another list for each row. Every category must be in that list.</summary>
    internal Series<int> ToCodes(ValueArray<string> categories)
    {
        if (categories == Categories)
            return Series<int>.FromOwnedArray(Name, codes);

        var positions = categories.Index().ToDictionary(entry => entry.Item, entry => entry.Index, StringComparer.Ordinal);
        int[] translation = [.. Categories.Select(category => positions[category])];
        return Series<int>.FromOwnedArray(Name, [.. codes.Select(code => translation[code])]);
    }

    private protected override ColumnSchema CreateSchema()
    {
        return Categories.IsEmpty ? new ColumnSchema(Name, DType.Category) : new ColumnSchema(Name, Categories);
    }

    internal override Series SelectRows(ReadOnlySpan<int> rows, int firstRow = 0)
    {
        var selected = new int[rows.Length];
        for (var i = 0; i < rows.Length; i++)
            selected[i] = codes[firstRow + rows[i]];

        return new CategoricalSeries(Name, Categories, selected);
    }
}
