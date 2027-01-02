using System.Globalization;

namespace HEAL.HeuristicLib.Tests.MachineLearning.Data;

public sealed class DataFrameTests
{
    [Fact]
    public void Constructor_PreservesHeterogeneousColumnOrder()
    {
        var x = new Series<double>("x", [1.0, 2.0]);
        var category = new Series<int>("category", [1, 2]);

        var data = new DataFrame([x, category]);

        data.RowCount.ShouldBe(2);
        data.ColumnCount.ShouldBe(2);
        data.Columns.ShouldBe([x, category]);
        data[0].ShouldBeSameAs(x);
        data[1].ShouldBeSameAs(category);
        data["x"].ShouldBeSameAs(x);
        data["category"].ShouldBeSameAs(category);
    }

    [Fact]
    public void Get_ReturnsTheTypedSeries()
    {
        var x = new Series<double>("x", [1.0]);
        var data = new DataFrame([x]);

        data.Get<double>("x").ShouldBeSameAs(x);
        data.TryGet("x", out var untyped).ShouldBeTrue();
        untyped.ShouldBeSameAs(x);
        data.TryGet<double>("x", out var typed).ShouldBeTrue();
        typed.ShouldBeSameAs(x);
    }

    [Fact]
    public void Lookup_ReportsMissingAndMismatchedColumns()
    {
        var data = new DataFrame([new Series<double>("x", [1.0])]);

        Should.Throw<KeyNotFoundException>(() => _ = data["missing"]);
        Should.Throw<InvalidOperationException>(() => data.Get<int>("x"));
        data.TryGet("X", out _).ShouldBeFalse();
        data.TryGet("missing", out _).ShouldBeFalse();
        data.TryGet<int>("x", out _).ShouldBeFalse();
    }

    [Fact]
    public void ArrayColumns_KeepTheirShapeBesideScalarColumns()
    {
        var data = new DataFrame(
        [
            new Series<double>("temperature", [20.0, 21.0]),
            Series.FromRows("spectrum", [[1.0, 2.0, 3.0], [4.0, 5.0, 6.0]])
        ]);

        data.RowCount.ShouldBe(2);
        data.GetArray<double>("spectrum")[1, 0].ShouldBe(4);
        data.TryGetArray<double>("spectrum", out var spectrum).ShouldBeTrue();
        spectrum[0, 2].ShouldBe(3);
    }

    [Fact]
    public void ArrayLookup_ReportsMissingAndMismatchedColumns()
    {
        var data = new DataFrame([Series.FromRows("spectrum", [[1.0, 2.0]])]);

        Should.Throw<KeyNotFoundException>(() => { data.GetArray<double>("missing"); });
        Should.Throw<InvalidOperationException>(() => { data.GetArray<int>("spectrum"); })
            .Message.ShouldBe("Series 'spectrum' has elements of type Float64, not Int32.");
        data.TryGetArray<double>("missing", out _).ShouldBeFalse();
        data.TryGetArray<int>("spectrum", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    public void Constructor_WithARowCount_HasNoColumns(int rowCount)
    {
        var data = new DataFrame(rowCount);

        data.RowCount.ShouldBe(rowCount);
        data.Columns.ShouldBeEmpty();
        data.TryGet("x", out _).ShouldBeFalse();
    }

    [Fact]
    public void Constructor_WithANegativeRowCount_Throws()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new DataFrame(-1));
    }

    [Fact]
    public void Constructor_RejectsDifferentSeriesLengths()
    {
        Should.Throw<ArgumentException>(() =>
            new DataFrame([
                new Series<double>("x", [1.0]),
                new Series<int>("category", [1, 2])
            ]));
    }

    [Fact]
    public void Constructor_RejectsDuplicateSeriesNames()
    {
        Should.Throw<ArgumentException>(() =>
            new DataFrame([
                new Series<double>("x", [1.0]),
                new Series<int>("x", [2])
            ]));
    }

    [Fact]
    public void FromMatrix_BuildsNamedSeriesFromMatrixColumns()
    {
        var data = DataFrame.FromMatrix(
            ["x0", "x1"],
            new[,]
            {
                { 1.0, 3.0 },
                { 2.0, 4.0 }
            });

        data.Get<double>("x0").GetValues().ToArray().ShouldBe([1.0, 2.0]);
        data.Get<double>("x1").GetValues().ToArray().ShouldBe([3.0, 4.0]);
    }

    [Fact]
    public void FromMatrix_WithoutColumns_KeepsTheNumberOfRows()
    {
        var data = DataFrame.FromMatrix([], new double[3, 0]);

        data.RowCount.ShouldBe(3);
        data.ColumnCount.ShouldBe(0);
    }

    [Fact]
    public void FromMatrix_RejectsWrongColumnNameCount()
    {
        Should.Throw<ArgumentException>(() =>
            DataFrame.FromMatrix(["x0"], new[,] { { 1.0, 2.0 } }));
    }

    [Fact]
    public void ReadCsv_InfersColumnTypesAndHandlesQuotedFields()
    {
        using var csv = new TemporaryCsvFile(
            """
            value,count,label,enabled
            1.5,1,"first, value",true
            2.25,2,second,false
            """);

        var data = DataFrame.ReadCsv(csv.Path);

        data.RowCount.ShouldBe(2);
        data.Get<double>("value").GetValues().ToArray().ShouldBe([1.5, 2.25]);
        data.Get<int>("count").GetValues().ToArray().ShouldBe([1, 2]);
        data.Get<string>("label").GetValues().ToArray().ShouldBe(["first, value", "second"]);
        data.Get<bool>("enabled").GetValues().ToArray().ShouldBe([true, false]);
    }

    [Fact]
    public void ReadCsv_UsesExplicitTypesDelimiterAndCulture()
    {
        using var csv = new TemporaryCsvFile(
            """
            value;group
            1,5;1
            2,75;2
            """);

        var data = DataFrame.ReadCsv(
            csv.Path,
            columns: [new("value"), new("group", DType.Int64)],
            delimiter: ';',
            culture: CultureInfo.GetCultureInfo("de-AT"));

        data.Get<double>("value").GetValues().ToArray().ShouldBe([1.5, 2.75]);
        data.Get<long>("group").GetValues().ToArray().ShouldBe([1L, 2L]);
    }

    // Under the invariant culture a comma separates thousands, so a decimal comma must not silently vanish: 1,5 is not 15.
    // .NET would also read 1,5 as a day in January or May, and 1.234,5 as a day in the year 234.
    [Theory]
    [InlineData("", "1,5", "0,001")]
    [InlineData("", "1,5", "2,75")]
    [InlineData("", "1,234.5", "2.5")]
    [InlineData("", "1 234.5", "2.5")]
    [InlineData("", "1 234", "2 500")]
    [InlineData("de-DE", "1.234,5", "2,5")]
    [InlineData("de-AT", "1.5", "2.7")]
    [InlineData("de-AT", "24.12.2026", "1.5")]
    [InlineData("de-AT", "1.234,5", "2,5")]
    [InlineData("de-AT", "-1.234,5", "2,5")]
    [InlineData("de-CH", "1,5", "2,7")]
    public void ReadCsv_KeepsNumbersInAnotherFormatAsText(string culture, string first, string second)
    {
        using var csv = new TemporaryCsvFile($"value\n{first}\n{second}\n");

        var data = DataFrame.ReadCsv(csv.Path, delimiter: ';', culture: CultureInfo.GetCultureInfo(culture));

        data.Get<string>("value").GetValues().ToArray().ShouldBe([first, second]);
    }

    [Theory]
    [InlineData("de-DE", "24.12.2026", "01.02.2025")]
    [InlineData("de-DE", "24.12.2026", "1.2.2025")]
    [InlineData("de-AT", "24.12.2026", "01.02.2025")]
    [InlineData("de-DE", "24.12.2026 00:00", "01.02.2025 00:00")]
    [InlineData("de-DE", "2026-12-24", "2025-02-01")]
    [InlineData("", "2026-12-24", "2025-02-01")]
    [InlineData("", "2026-12-24T00:00:00", "2025-02-01T00:00:00")]
    [InlineData("", "12/24/2026", "02/01/2025")]
    [InlineData("", "2026 12 24", "2025 02 01")]
    public void ReadCsv_InfersDates(string culture, string first, string second)
    {
        using var csv = new TemporaryCsvFile($"value\n{first}\n{second}\n");

        var data = DataFrame.ReadCsv(csv.Path, delimiter: ';', culture: CultureInfo.GetCultureInfo(culture));

        data.Get<DateTime>("value").GetValues().ToArray().ShouldBe([
            new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Unspecified),
            new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Unspecified)
        ]);
    }

    [Theory]
    [InlineData(DType.Float32)]
    [InlineData(DType.Float64)]
    [InlineData(DType.Decimal)]
    public void ReadCsv_RejectsThousandsSeparatorsInARequestedNumericColumn(DType dataType)
    {
        using var csv = new TemporaryCsvFile("value\n1.5\n1,5\n");

        Should.Throw<FormatException>(() => DataFrame.ReadCsv(csv.Path, columns: [new("value", dataType)], delimiter: ';'))
            .Message.ShouldBe($"Value '1,5' in column 'value' at data row 1 cannot be parsed as {dataType}.");
    }

    [Fact]
    public void ReadCsv_GeneratesNamesWithoutAHeader()
    {
        using var csv = new TemporaryCsvFile(
            """
            1.5,alpha
            2.0,beta
            """);

        var data = DataFrame.ReadCsv(csv.Path, hasHeader: false);

        data.Columns.Select(x => x.Name).ShouldBe(["Column0", "Column1"]);
        data.Get<double>("Column0").GetValues().ToArray().ShouldBe([1.5, 2.0]);
        data.Get<string>("Column1").GetValues().ToArray().ShouldBe(["alpha", "beta"]);
    }

    [Fact]
    public void ReadCsv_ReadsAHeaderWithoutRowsAsEmptyStringColumns()
    {
        using var csv = new TemporaryCsvFile("x,y");

        var data = DataFrame.ReadCsv(csv.Path);

        data.RowCount.ShouldBe(0);
        data.Columns.Select(x => x.Name).ShouldBe(["x", "y"]);
        data.Get<string>("x").GetValues().ToArray().ShouldBeEmpty();
    }

    [Fact]
    public void ReadCsv_RejectsAnEmptyFile()
    {
        using var csv = new TemporaryCsvFile("");

        Should.Throw<InvalidDataException>(() => DataFrame.ReadCsv(csv.Path));
        Should.Throw<InvalidDataException>(() => DataFrame.ReadCsv(csv.Path, hasHeader: false));
    }

    [Fact]
    public void ReadCsv_SkipsBlankLines()
    {
        using var csv = new TemporaryCsvFile("x,y\n\n1,2\n\n3,4\n");

        var data = DataFrame.ReadCsv(csv.Path);

        data.Get<int>("x").GetValues().ToArray().ShouldBe([1, 3]);
        data.Get<int>("y").GetValues().ToArray().ShouldBe([2, 4]);
    }

    [Theory]
    [InlineData("x,y\n1,a\"b\n")]
    [InlineData("x,y\n1,\"a\"b\n")]
    public void ReadCsv_RejectsMalformedQuotes(string content)
    {
        using var csv = new TemporaryCsvFile(content);

        Should.Throw<FormatException>(() => DataFrame.ReadCsv(csv.Path));
    }

    [Fact]
    public void ReadCsv_RejectsARowWithAnotherNumberOfFields()
    {
        using var csv = new TemporaryCsvFile(
            """
            x,y
            1,2
            3
            """);

        Should.Throw<FormatException>(() => DataFrame.ReadCsv(csv.Path)).Message.ShouldBe("CSV row 3 has 1 fields; expected 2.");
    }

    // One value per column needs the wider type: the first integer beyond the int range, a fraction in an integer
    // column, and a text among dates.
    [Fact]
    public void ReadCsv_InfersTheNarrowestTypeThatHoldsTheWholeColumn()
    {
        using var csv = new TemporaryCsvFile(
            """
            id,ratio,day,mixed
            1,1,2024-02-29,2024-02-29
            2147483648,0.5,2024-03-01,unknown
            """);

        var data = DataFrame.ReadCsv(csv.Path);

        data.Get<long>("id").GetValues().ToArray().ShouldBe([1L, 2147483648L]);
        data.Get<double>("ratio").GetValues().ToArray().ShouldBe([1.0, 0.5]);
        data.Get<DateTime>("day").GetValues().ToArray().ShouldBe(
        [
            new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Unspecified),
            new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Unspecified)
        ]);
        data.Get<string>("mixed").GetValues().ToArray().ShouldBe(["2024-02-29", "unknown"]);
    }

    [Fact]
    public void ReadCsv_ReadsEveryRequestedColumnType()
    {
        using var csv = new TemporaryCsvFile(
            """
            text,flag,count,id,single,price,day,ratio,machine
            1,true,2,3,0.5,0.1,2024-02-29,3,4
            """);

        ColumnSchema[] columns =
        [
            new("text", DType.String), new("flag", DType.Boolean), new("count", DType.Int32), new("id", DType.Int64), new("single", DType.Float32),
            new("price", DType.Decimal), new("day", DType.DateTime), new("ratio"), new("machine", ["4"])
        ];
        columns.Select(column => column.DType).ShouldBe(Enum.GetValues<DType>(), ignoreOrder: true);

        var data = DataFrame.ReadCsv(csv.Path, columns);

        data.Schema.Columns.ShouldBe(columns);

        data.Get<string>("text").GetValues().ToArray().ShouldBe(["1"]);
        data.Get<bool>("flag").GetValues().ToArray().ShouldBe([true]);
        data.Get<int>("count").GetValues().ToArray().ShouldBe([2]);
        data.Get<long>("id").GetValues().ToArray().ShouldBe([3L]);
        data.Get<float>("single").GetValues().ToArray().ShouldBe([0.5f]);
        data.Get<decimal>("price").GetValues().ToArray().ShouldBe([0.1m]);
        data.Get<DateTime>("day").GetValues().ToArray().ShouldBe([new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Unspecified)]);
        data.Get<double>("ratio").GetValues().ToArray().ShouldBe([3.0]);
        GetCategories(data, "machine").ShouldBe(["4"]);
    }

    private const string MachineTable =
        """
        id,machine,speed,note
        7,mill,1,a
        8,lathe,2,b
        9,mill,3,a
        """;

    [Fact]
    public void ReadCsv_WithColumns_InfersTheOthersAsWithoutThem()
    {
        using var csv = new TemporaryCsvFile(MachineTable);

        var data = DataFrame.ReadCsv(csv.Path, columns: [new("speed"), new("machine", DType.Category)]);

        data.Schema.Columns.ShouldBe([new("id", DType.Int32), new("machine", ["lathe", "mill"]), new("speed"), new("note", DType.String)]);
        GetCategories(data, "machine").ShouldBe(["mill", "lathe", "mill"]);
        data.Get<double>("speed").GetValues().ToArray().ShouldBe([1.0, 2.0, 3.0]);

        var inferred = DataFrame.ReadCsv(csv.Path);
        inferred.Schema.Columns.Select(column => column.DType).ShouldBe([DType.Int32, DType.String, DType.Int32, DType.String]);
        DataFrame.ReadCsv(csv.Path, columns: []).Schema.ShouldBe(inferred.Schema);
    }

    [Fact]
    public void ReadCsv_WithASchema_ReadsExactlyItsColumnsInItsOrder()
    {
        using var csv = new TemporaryCsvFile(MachineTable);
        var schema = new DataSchema([new("speed", DType.Float32), new("machine", ["press", "mill", "lathe"])]);

        var data = DataFrame.ReadCsv(csv.Path, schema);

        data.Schema.ShouldBe(schema);
        data.Get<float>("speed").GetValues().ToArray().ShouldBe([1f, 2f, 3f]);
        GetCategories(data, "machine").ShouldBe(["mill", "lathe", "mill"]);
        DataFrame.ReadCsv(csv.Path, data.Schema).Schema.ShouldBe(schema);
    }

    [Fact]
    public void ReadCsv_WithAnEmptySchema_KeepsTheNumberOfRows()
    {
        using var csv = new TemporaryCsvFile(MachineTable);

        var data = DataFrame.ReadCsv(csv.Path, new DataSchema([]));

        data.RowCount.ShouldBe(3);
        data.Schema.Columns.ShouldBeEmpty();
    }

    [Fact]
    public void ReadCsv_WithColumns_HasTheSameOptionsForTheFormatOfTheFile()
    {
        using var csv = new TemporaryCsvFile("mill;1,5\nlathe;2\n");
        var german = CultureInfo.GetCultureInfo("de-DE");

        var some = DataFrame.ReadCsv(csv.Path, [new("Column0", DType.Category)], ';', hasHeader: false, german);
        var all = DataFrame.ReadCsv(csv.Path, new DataSchema([new("Column1"), new("Column0", ["lathe", "mill"])]), ';', hasHeader: false, german);

        foreach (var data in new[] { some, all })
        {
            data.Get<double>("Column1").GetValues().ToArray().ShouldBe([1.5, 2.0]);
            GetCategories(data, "Column0").ShouldBe(["mill", "lathe"]);
        }
    }

    [Fact]
    public void ReadCsv_AFileWithOnlyAHeader_HasCategoriesOnlyFromTheList()
    {
        using var csv = new TemporaryCsvFile("machine,color\n");

        var data = DataFrame.ReadCsv(csv.Path, columns: [new("machine", ["mill"]), new("color", DType.Category)]);

        data.RowCount.ShouldBe(0);
        data.Schema.Columns.ShouldBe([new("machine", ["mill"]), new("color", DType.Category)]);
    }

    [Fact]
    public void ReadCsv_AWrongValue_IsNamedWithItsColumnAndRow()
    {
        using var csv = new TemporaryCsvFile(MachineTable);
        using var gap = new TemporaryCsvFile("machine,speed\nmill,1\n,2\n");

        ErrorOf(csv, new("machine", ["lathe", "press"])).ShouldBe("Value 'mill' in column 'machine' at data row 0 is none of its categories: lathe, press.");
        ErrorOf(csv, new("machine")).ShouldBe("Value 'mill' in column 'machine' at data row 0 cannot be parsed as Float64.");
        ErrorOf(gap, new("machine", DType.Category)).ShouldBe("Value '' in column 'machine' at data row 1 is empty. A category needs a name.");
        ErrorOf(gap, new("machine", ["mill"])).ShouldBe("Value '' in column 'machine' at data row 1 is empty. A category needs a name.");

        static string ErrorOf(TemporaryCsvFile file, ColumnSchema column)
        {
            var message = Should.Throw<FormatException>(() => DataFrame.ReadCsv(file.Path, columns: [column])).Message;
            Should.Throw<FormatException>(() => DataFrame.ReadCsv(file.Path, new DataSchema([column]))).Message.ShouldBe(message);

            return message;
        }
    }

    [Fact]
    public void ReadCsv_AWrongColumn_IsNamed()
    {
        using var csv = new TemporaryCsvFile("a,b,b\n1,2,3\n");

        ErrorOf(new("a"), new("x"), new("y")).ShouldBe("The CSV file has no column 'x', 'y'. Its columns are 'a', 'b', 'b'.");
        ErrorOf(new ColumnSchema("A")).ShouldStartWith("The CSV file has no column 'A'.");
        ErrorOf(new ColumnSchema("b")).ShouldBe("The CSV file has more than one column 'b'.");
        ErrorOf(new ColumnSchema("a", DType.Float64, [3])).ShouldBe("Column 'a' has an array of shape [3] in each row, but a CSV file has one value.");
        Should.Throw<ArgumentException>(() => DataFrame.ReadCsv(csv.Path, columns: [new("a"), new("a", DType.Int32)])).Message
            .ShouldStartWith("Column 'a' is specified more than once.");

        string ErrorOf(params ColumnSchema[] columns)
        {
            var some = Should.Throw<ArgumentException>(() => DataFrame.ReadCsv(csv.Path, columns));
            var all = Should.Throw<ArgumentException>(() => DataFrame.ReadCsv(csv.Path, new DataSchema(columns)));
            some.ParamName.ShouldBe("columns");
            all.ParamName.ShouldBe("schema");

            var message = some.Message.Replace(" (Parameter 'columns')", "", StringComparison.Ordinal);
            all.Message.ShouldBe($"{message} (Parameter 'schema')");
            return message;
        }
    }

    private static IEnumerable<string> GetCategories(DataFrame data, string column)
    {
        return Enumerable.Range(0, data.RowCount).Select(data[column].ShouldBeOfType<CategoricalSeries>().GetCategory);
    }

    private sealed class TemporaryCsvFile : IDisposable
    {
        public TemporaryCsvFile(string content)
        {
            Path = System.IO.Path.GetTempFileName();
            File.WriteAllText(Path, content);
        }

        public string Path { get; }

        public void Dispose() => File.Delete(Path);
    }
}
