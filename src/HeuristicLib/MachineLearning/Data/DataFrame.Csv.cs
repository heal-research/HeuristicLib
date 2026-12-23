using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using CsvHelper;

namespace HEAL.HeuristicLib.MachineLearning;

public sealed partial class DataFrame
{
    /// <summary>
    /// Reads a delimited text file into a data frame.
    /// When <paramref name="dataTypes"/> is omitted, each complete column is inferred as <see cref="bool"/>, <see cref="int"/>, <see cref="long"/>, <see cref="double"/>, <see cref="DateTime"/>, or <see cref="string"/>, in that order.
    /// </summary>
    /// <remarks>
    /// <paramref name="culture"/> defines the decimal separator and defaults to the invariant culture. Numbers with thousands
    /// separators or with the decimal separator of another culture are not read as numbers or inferred as dates: an inferred
    /// column of them is a <see cref="string"/> column, and a requested numeric type throws a <see cref="FormatException"/>.
    /// </remarks>
    public static DataFrame ReadCsv(string path, char delimiter = ',', bool hasHeader = true, IReadOnlyList<Type>? dataTypes = null, CultureInfo? culture = null)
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

        if (dataTypes is not null && dataTypes.Count != columnCount)
            throw new ArgumentException($"The CSV file has {columnCount} columns but {dataTypes.Count} data types were supplied.", nameof(dataTypes));

        var values = new List<string>[columnCount];
        for (var columnIndex = 0; columnIndex < columnCount; columnIndex++)
            values[columnIndex] = [];

        while (hasRecord)
        {
            if (reader.FieldCount != columnCount)
                throw new FormatException($"CSV row {reader.LineNumber} has {reader.FieldCount} fields; expected {columnCount}.");

            for (var columnIndex = 0; columnIndex < columnCount; columnIndex++)
                values[columnIndex].Add(reader.GetString(columnIndex));

            hasRecord = reader.Read();
        }

        var columns = new Series[columnCount];
        for (var columnIndex = 0; columnIndex < columnCount; columnIndex++)
        {
            var dataType = dataTypes?[columnIndex] ?? InferDataType(values[columnIndex], culture);
            columns[columnIndex] = CreateSeries(names[columnIndex], values[columnIndex], dataType, culture);
        }

        return new DataFrame(columns);
    }

    private static Type InferDataType(IReadOnlyList<string> values, CultureInfo culture)
    {
        if (values.Count == 0)
            return typeof(string);

        if (AllValuesParse<bool>(values, culture))
            return typeof(bool);
        if (AllValuesParse<int>(values, culture))
            return typeof(int);
        if (AllValuesParse<long>(values, culture))
            return typeof(long);
        if (values.All(value => double.TryParse(value, NumberStyles.Float, culture, out _)))
            return typeof(double);
        if (values.All(value => !IsNumberInAnotherFormat(value) && DateTime.TryParse(value, culture, out _)))
            return typeof(DateTime);

        return typeof(string);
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

    private static Series CreateSeries(string name, IReadOnlyList<string> values, Type dataType, IFormatProvider formatProvider)
    {
        if (dataType == typeof(string))
            return Series<string>.FromOwnedArray(name, values.ToArray());
        if (dataType == typeof(bool))
            return ParseSeries<bool>(name, values, formatProvider);
        if (dataType == typeof(int))
            return ParseSeries<int>(name, values, formatProvider);
        if (dataType == typeof(long))
            return ParseSeries<long>(name, values, formatProvider);
        if (dataType == typeof(float))
            return ParseNumberSeries<float>(name, values, NumberStyles.Float, formatProvider);
        if (dataType == typeof(double))
            return ParseNumberSeries<double>(name, values, NumberStyles.Float, formatProvider);
        if (dataType == typeof(decimal))
            return ParseNumberSeries<decimal>(name, values, NumberStyles.Number & ~NumberStyles.AllowThousands, formatProvider);
        if (dataType == typeof(DateTime))
            return ParseSeries<DateTime>(name, values, formatProvider);

        throw new NotSupportedException($"CSV columns of type {dataType.Name} are not supported.");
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
                throw new FormatException($"Value '{value}' in column '{name}' at data row {rowIndex} cannot be parsed as {typeof(T).Name}.");

            parsedValues[rowIndex] = parsedValue;
        }

        return Series<T>.FromOwnedArray(name, parsedValues);
    }
}
