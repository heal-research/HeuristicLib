using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using CsvHelper;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.MachineLearning;

public sealed partial class DataFrame
{
    /// <summary>
    /// Reads a delimited text file into a data frame.
    /// The type of each complete column is inferred as <see cref="DType.Boolean"/>, <see cref="DType.Int32"/>,
    /// <see cref="DType.Int64"/>, <see cref="DType.Float64"/>, <see cref="DType.DateTime"/> or <see cref="DType.String"/>, in that order.
    /// </summary>
    /// <remarks>
    /// <paramref name="culture"/> defines the decimal separator and defaults to the invariant culture. Numbers with thousands
    /// separators or with the decimal separator of another culture are not read as numbers or inferred as dates. A
    /// column of them is a <see cref="DType.String"/> column. If its <see cref="ColumnSchema"/> requests a numeric type, it throws a
    /// <see cref="FormatException"/>.
    /// </remarks>
    public static DataFrame ReadCsv(string path, char delimiter = ',', bool hasHeader = true, CultureInfo? culture = null)
    {
        return ReadCsv(path, delimiter, hasHeader, culture, names => [.. names.Select(CsvColumn.Infer)]);
    }

    /// <summary>Reads a delimited text file into a data frame, some columns with a given type and the others with an inferred one.</summary>
    /// <param name="path">The file.</param>
    /// <param name="columns">
    /// The columns with a given type, in any order. A category column with a list of names accepts only these. Without a list, its
    /// categories are the different values in ordinal order. The type of a column that is missing here is inferred as by
    /// <see cref="ReadCsv(string, char, bool, CultureInfo)"/>, which never finds categories.
    /// </param>
    /// <param name="delimiter">The character between two values.</param>
    /// <param name="hasHeader">Whether the first line has the names. Without them, the columns are <c>Column0</c>, <c>Column1</c> and so on.</param>
    /// <param name="culture">Defines the decimal separator and defaults to the invariant culture.</param>
    /// <returns>All columns in the order of the file.</returns>
    /// <exception cref="ArgumentException">
    /// The file does not have a column or has it more than once, the list has it more than once, or it has an array in each row.
    /// </exception>
    /// <exception cref="FormatException">A value does not fit to its column, or a category is empty.</exception>
    public static DataFrame ReadCsv(
        string path, IReadOnlyList<ColumnSchema> columns, char delimiter = ',', bool hasHeader = true, CultureInfo? culture = null)
    {
        if (columns.GroupBy(column => column.Name, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1) is { Key: string duplicate })
            throw new ArgumentException($"Column '{duplicate}' is specified more than once.", nameof(columns));

        return ReadCsv(path, delimiter, hasHeader, culture, names =>
        {
            var found = FindColumns(names, columns, nameof(columns)).ToDictionary(column => column.Position);
            return [.. names.Select((name, position) => found.GetValueOrDefault(position, CsvColumn.Infer(name, position)))];
        });
    }

    /// <summary>Reads the columns of a schema from a delimited text file, such as new data for a model.</summary>
    /// <param name="path"><inheritdoc cref="ReadCsv(string, IReadOnlyList{ColumnSchema}, char, bool, CultureInfo)" path="/param[@name='path']"/></param>
    /// <param name="schema">
    /// The columns to read, for example <see cref="Schema"/> of the training data. A category column with a list of names accepts
    /// only these. Without a list, its categories are the different values in ordinal order.
    /// </param>
    /// <param name="delimiter"><inheritdoc cref="ReadCsv(string, IReadOnlyList{ColumnSchema}, char, bool, CultureInfo)" path="/param[@name='delimiter']"/></param>
    /// <param name="hasHeader"><inheritdoc cref="ReadCsv(string, IReadOnlyList{ColumnSchema}, char, bool, CultureInfo)" path="/param[@name='hasHeader']"/></param>
    /// <param name="culture"><inheritdoc cref="ReadCsv(string, IReadOnlyList{ColumnSchema}, char, bool, CultureInfo)" path="/param[@name='culture']"/></param>
    /// <returns>Exactly these columns in the order of the schema. Others in the file are skipped.</returns>
    /// <exception cref="ArgumentException">The file does not have a column or has it more than once, or it has an array in each row.</exception>
    /// <exception cref="FormatException">A value does not fit to its column, or a category is empty.</exception>
    public static DataFrame ReadCsv(string path, DataSchema schema, char delimiter = ',', bool hasHeader = true, CultureInfo? culture = null)
    {
        return ReadCsv(path, delimiter, hasHeader, culture, names => FindColumns(names, schema.Columns, nameof(schema)));
    }

    /// <param name="path">The file.</param>
    /// <param name="delimiter">The character between two values.</param>
    /// <param name="hasHeader">Whether the first line has the names.</param>
    /// <param name="culture">Defines how to read numbers and dates.</param>
    /// <param name="selectColumns">Chooses the columns of the result from the names in the file, before the rows are read.</param>
    private static DataFrame ReadCsv(
        string path, char delimiter, bool hasHeader, CultureInfo? culture, Func<string[], IReadOnlyList<CsvColumn>> selectColumns)
    {
        culture ??= CultureInfo.InvariantCulture;

        var options = new CsvReaderOptions
        {
            Separator = delimiter,
            HasHeader = hasHeader,
            MalformedData = CsvMalformedDataHandling.Throw,
            TrackLineNumbers = true
        };

        using var textReader = File.OpenText(path);
        using var reader = CsvReader.Create(textReader, options);

        // The first Read also reads the header, so a file with only a header has columns but no record.
        var hasRecord = reader.Read();
        var fieldCount = hasRecord ? reader.FieldCount : 0;
        var columnCount = hasHeader ? reader.Headers.Count : fieldCount;
        if (columnCount == 0)
            throw new InvalidDataException("The CSV file does not contain any columns.");

        var names = new string[columnCount];
        for (var columnIndex = 0; columnIndex < columnCount; columnIndex++)
            names[columnIndex] = hasHeader ? reader.Headers[columnIndex] : $"Column{columnIndex}";

        var columns = selectColumns(names);
        List<string>[] values = [.. columns.Select(_ => new List<string>())];
        var rowCount = 0;
        while (hasRecord)
        {
            if (reader.FieldCount != columnCount)
                throw new FormatException($"CSV row {reader.LineNumber} has {reader.FieldCount} fields; expected {columnCount}.");

            for (var i = 0; i < values.Length; i++)
                values[i].Add(reader.GetString(columns[i].Position));

            rowCount++;
            hasRecord = reader.Read();
        }

        return columns.Count == 0
            ? new DataFrame(rowCount)
            : new DataFrame(columns.Zip(values, (column, text) => CreateSeries(column, text, culture)));
    }

    /// <summary>Finds wanted columns among the names of a file.</summary>
    private static CsvColumn[] FindColumns(string[] names, IReadOnlyList<ColumnSchema> wanted, string parameterName)
    {
        string[] missing = [.. wanted.Select(column => column.Name).Except(names, StringComparer.Ordinal)];
        if (missing.Length > 0)
            throw new ArgumentException($"The CSV file has no column {FormatNames(missing)}. Its columns are {FormatNames(names)}.", parameterName);
        if (wanted.FirstOrDefault(column => names.Count(name => name == column.Name) > 1) is ColumnSchema ambiguous)
            throw new ArgumentException($"The CSV file has more than one column '{ambiguous.Name}'.", parameterName);
        if (wanted.FirstOrDefault(column => column.Shape.Rank > 0) is ColumnSchema array)
            throw new ArgumentException($"Column '{array.Name}' has an array of shape {array.Shape} in each row, but a CSV file has one value.", parameterName);

        return [.. wanted.Select(column => new CsvColumn(Array.IndexOf(names, column.Name), column.Name, column.DType, column.Categories))];

        static string FormatNames(string[] names) => string.Join(", ", names.Select(name => $"'{name}'"));
    }

    /// <summary>One column of the result.</summary>
    /// <param name="Position">Its position in the file.</param>
    /// <param name="Name">The name.</param>
    /// <param name="DType">The type, or <see langword="null"/> to infer it.</param>
    /// <param name="Categories">The allowed categories, or none to find them in the file.</param>
    private sealed record CsvColumn(int Position, string Name, DType? DType, ValueArray<string> Categories)
    {
        internal static CsvColumn Infer(string name, int position) => new(position, name, DType: null, Categories: []);
    }

    private static DType InferDataType(IReadOnlyList<string> values, CultureInfo culture)
    {
        if (values.Count == 0)
            return DType.String;

        if (AllValuesParse<bool>(values, culture))
            return DType.Boolean;
        if (AllValuesParse<int>(values, culture))
            return DType.Int32;
        if (AllValuesParse<long>(values, culture))
            return DType.Int64;
        if (values.All(value => double.TryParse(value, NumberStyles.Float, culture, out _)))
            return DType.Float64;
        if (values.All(value => !IsNumberInAnotherFormat(value) && DateTime.TryParse(value, culture, out _)))
            return DType.DateTime;

        return DType.String;
    }

    // DateTime.TryParse reads "1.5" as a day in January or May, and "1.234,5" as a day in the year 234. A date of digits,
    // points, commas and spaces only, such as "24.12.2026", has two points or two spaces. A number with that many, such as
    // "1.234.567", needs no check here because DateTime.TryParse rejects it. With a decimal comma, a month such as
    // "12.2026", a day such as "24.12" and a Finnish time such as "12.30" also look like numbers in another format, so a
    // column of them stays text.
    private static bool IsNumberInAnotherFormat(string value)
    {
        var unsigned = value.Trim().TrimStart('-', '+');

        return unsigned.All(character => char.IsAsciiDigit(character) || char.IsWhiteSpace(character) || character is '.' or ',')
            && unsigned.Count(character => character == '.') < 2
            && unsigned.Count(char.IsWhiteSpace) < 2;
    }

    private static bool AllValuesParse<T>(IReadOnlyList<string> values, IFormatProvider formatProvider)
        where T : IParsable<T>
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (!T.TryParse(values[i], formatProvider, out _))
                return false;
        }

        return true;
    }

    private static Series CreateSeries(CsvColumn column, List<string> values, CultureInfo culture)
    {
        var name = column.Name;
        return (column.DType ?? InferDataType(values, culture)) switch
        {
            DType.Float64 => ParseNumberSeries<double>(name, values, NumberStyles.Float, culture),
            DType.Float32 => ParseNumberSeries<float>(name, values, NumberStyles.Float, culture),
            DType.Decimal => ParseNumberSeries<decimal>(name, values, NumberStyles.Number & ~NumberStyles.AllowThousands, culture),
            DType.Int32 => ParseSeries<int>(name, values, culture),
            DType.Int64 => ParseSeries<long>(name, values, culture),
            DType.Boolean => ParseSeries<bool>(name, values, culture),
            DType.String => Series<string>.FromOwnedArray(name, [.. values]),
            DType.DateTime => ParseSeries<DateTime>(name, values, culture),
            DType.Category => CreateCategoricalSeries(name, values, column.Categories),
            _ => throw new UnreachableException()
        };
    }

    private static CategoricalSeries CreateCategoricalSeries(string name, List<string> values, ValueArray<string> categories)
    {
        var emptyRow = values.FindIndex(string.IsNullOrWhiteSpace);
        if (emptyRow >= 0)
            throw new FormatException($"Value '{values[emptyRow]}' in column '{name}' at data row {emptyRow} is empty. A category needs a name.");
        if (categories.IsEmpty)
            return new CategoricalSeries(name, values);

        var known = categories.ToHashSet(StringComparer.Ordinal);
        var unknownRow = values.FindIndex(value => !known.Contains(value));
        return unknownRow < 0
            ? new CategoricalSeries(name, values, categories)
            : throw new FormatException(
                $"Value '{values[unknownRow]}' in column '{name}' at data row {unknownRow} is none of its categories: {string.Join(", ", categories)}.");
    }

    private delegate bool ValueParser<T>(string value, IFormatProvider formatProvider, [MaybeNullWhen(false)] out T result);

    private static Series<T> ParseNumberSeries<T>(string name, IReadOnlyList<string> values, NumberStyles styles, IFormatProvider formatProvider)
        where T : INumberBase<T>
    {
        return ParseSeries(name, values, formatProvider,
            (string value, IFormatProvider provider, [MaybeNullWhen(false)] out T result) => T.TryParse(value, styles, provider, out result));
    }

    private static Series<T> ParseSeries<T>(string name, IReadOnlyList<string> values, IFormatProvider formatProvider)
        where T : IParsable<T>
    {
        return ParseSeries<T>(name, values, formatProvider, T.TryParse);
    }

    private static Series<T> ParseSeries<T>(string name, IReadOnlyList<string> values, IFormatProvider formatProvider, ValueParser<T> tryParse)
        where T : notnull
    {
        var parsedValues = new T[values.Count];
        for (var rowIndex = 0; rowIndex < values.Count; rowIndex++)
        {
            var value = values[rowIndex];
            if (!tryParse(value, formatProvider, out var parsedValue))
            {
                throw new FormatException(
                    $"Value '{value}' in column '{name}' at data row {rowIndex} cannot be parsed as {DType.Of<T>()}.");
            }

            parsedValues[rowIndex] = parsedValue;
        }

        return Series<T>.FromOwnedArray(name, parsedValues);
    }
}
