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

        data.Get<double>("x0").Values.ToArray().ShouldBe([1.0, 2.0]);
        data.Get<double>("x1").Values.ToArray().ShouldBe([3.0, 4.0]);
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
        data.Get<double>("value").Values.ToArray().ShouldBe([1.5, 2.25]);
        data.Get<int>("count").Values.ToArray().ShouldBe([1, 2]);
        data.Get<string>("label").Values.ToArray().ShouldBe(["first, value", "second"]);
        data.Get<bool>("enabled").Values.ToArray().ShouldBe([true, false]);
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
            delimiter: ';',
            dataTypes: [typeof(double), typeof(long)],
            culture: CultureInfo.GetCultureInfo("de-AT"));

        data.Get<double>("value").Values.ToArray().ShouldBe([1.5, 2.75]);
        data.Get<long>("group").Values.ToArray().ShouldBe([1L, 2L]);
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

        data.Get<string>("value").Values.ToArray().ShouldBe([first, second]);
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

        data.Get<DateTime>("value").Values.ToArray().ShouldBe([
            new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Unspecified),
            new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Unspecified)
        ]);
    }

    [Theory]
    [InlineData(typeof(float))]
    [InlineData(typeof(double))]
    [InlineData(typeof(decimal))]
    public void ReadCsv_RejectsThousandsSeparatorsInARequestedNumericColumn(Type dataType)
    {
        using var csv = new TemporaryCsvFile("value\n1.5\n1,5\n");

        Should.Throw<FormatException>(() => DataFrame.ReadCsv(csv.Path, delimiter: ';', dataTypes: [dataType]))
            .Message.ShouldBe($"Value '1,5' in column 'value' at data row 1 cannot be parsed as {dataType.Name}.");
    }

    [Fact]
    public void ReadCsv_GeneratesNamesWithoutAHeader()
    {
        using var csv = new TemporaryCsvFile(
            """
            1.0,alpha
            2.0,beta
            """);

        var data = DataFrame.ReadCsv(
            csv.Path,
            hasHeader: false,
            dataTypes: [typeof(double), typeof(string)]);

        data.Columns.Select(x => x.Name).ShouldBe(["Column0", "Column1"]);
        data.Get<double>("Column0").Values.ToArray().ShouldBe([1.0, 2.0]);
        data.Get<string>("Column1").Values.ToArray().ShouldBe(["alpha", "beta"]);
    }

    [Fact]
    public void ReadCsv_ReadsAHeaderWithoutRowsAsEmptyStringColumns()
    {
        using var csv = new TemporaryCsvFile("x,y");

        var data = DataFrame.ReadCsv(csv.Path);

        data.RowCount.ShouldBe(0);
        data.Columns.Select(x => x.Name).ShouldBe(["x", "y"]);
        data.Get<string>("x").Values.ToArray().ShouldBeEmpty();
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

        data.Get<int>("x").Values.ToArray().ShouldBe([1, 3]);
        data.Get<int>("y").Values.ToArray().ShouldBe([2, 4]);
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
    public void ReadCsv_RejectsSchemaAndRowWidthMismatches()
    {
        using var csv = new TemporaryCsvFile(
            """
            x,y
            1,2
            3
            """);

        Should.Throw<ArgumentException>(() =>
            DataFrame.ReadCsv(csv.Path, dataTypes: [typeof(double)]));
        Should.Throw<FormatException>(() =>
            DataFrame.ReadCsv(csv.Path, dataTypes: [typeof(double), typeof(double)]));
    }

    [Fact]
    public void ReadCsv_RejectsUnsupportedAndInvalidExplicitTypes()
    {
        using var csv = new TemporaryCsvFile(
            """
            value
            text
            """);

        Should.Throw<NotSupportedException>(() =>
            DataFrame.ReadCsv(csv.Path, dataTypes: [typeof(Guid)]));
        Should.Throw<FormatException>(() =>
            DataFrame.ReadCsv(csv.Path, dataTypes: [typeof(double)]));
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

        data.Get<long>("id").Values.ToArray().ShouldBe([1L, 2147483648L]);
        data.Get<double>("ratio").Values.ToArray().ShouldBe([1.0, 0.5]);
        data.Get<DateTime>("day").Values.ToArray().ShouldBe([new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Unspecified)]);
        data.Get<string>("mixed").Values.ToArray().ShouldBe(["2024-02-29", "unknown"]);
    }

    [Fact]
    public void ReadCsv_ReadsEveryRequestedColumnType()
    {
        using var csv = new TemporaryCsvFile(
            """
            text,flag,count,id,single,price,day
            1,true,2,3,0.5,0.1,2024-02-29
            """);

        var data = DataFrame.ReadCsv(
            csv.Path,
            dataTypes: [typeof(string), typeof(bool), typeof(int), typeof(long), typeof(float), typeof(decimal), typeof(DateTime)]);

        data.Get<string>("text").Values.ToArray().ShouldBe(["1"]);
        data.Get<bool>("flag").Values.ToArray().ShouldBe([true]);
        data.Get<int>("count").Values.ToArray().ShouldBe([2]);
        data.Get<long>("id").Values.ToArray().ShouldBe([3L]);
        data.Get<float>("single").Values.ToArray().ShouldBe([0.5f]);
        data.Get<decimal>("price").Values.ToArray().ShouldBe([0.1m]);
        data.Get<DateTime>("day").Values.ToArray().ShouldBe([new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Unspecified)]);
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
