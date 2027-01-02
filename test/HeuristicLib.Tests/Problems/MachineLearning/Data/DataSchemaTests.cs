namespace HEAL.HeuristicLib.Tests.MachineLearning.Data;

public sealed class DataSchemaTests
{
    private static readonly DataFrame Table = new(
    [
        new Series<double>("speed", [1.5, 2.5]),
        Series.FromRows("spectrum", [[1.0, 2.0, 3.0], [4.0, 5.0, 6.0]]),
        new Series<bool>("isActive", [true, false])
    ]);

    [Fact]
    public void ASchemaReadFromATable_EqualsTheSameSchemaWrittenByHand()
    {
        var declared = new DataSchema([new("speed"), new("spectrum", shape: [3]), new("isActive", DType.Boolean)]);

        Table.Schema.ShouldBe(declared);
        Table.Schema.GetHashCode().ShouldBe(declared.GetHashCode());
        Table["spectrum"].Schema.ShouldBe(declared["spectrum"]);
        declared.Columns[0].ShouldBe(new ColumnSchema("speed", DType.Float64, []));
    }

    [Fact]
    public void Equality_ComparesEveryPartOfTheColumnsAndTheirOrder()
    {
        var schema = new DataSchema([new("a"), new("b")]);

        DataSchema[] others =
        [
            new([new("b"), new("a")]),
            new([new("a")]),
            new([new("a"), new("B")]),
            new([new("a"), new("b", DType.Float32)]),
            new([new("a"), new("b", shape: [1])]),
            new([])
        ];
        others.ShouldAllBe(other => other != schema);
    }

    [Fact]
    public void TheNumberOfRows_IsNotPartOfTheSchema()
    {
        var noRows = new DataFrame(
        [
            new Series<double>("speed", []),
            new Series<double>("spectrum", new NDArray<double>([0, 3], [])),
            new Series<bool>("isActive", [])
        ]);

        noRows.Schema.ShouldBe(Table.Schema);
        Table.Schema.Matches(noRows).ShouldBeTrue();
        new DataFrame(rowCount: 5).Schema.ShouldBe(new DataSchema([]));
    }

    [Fact]
    public void Names_MustBeUniqueAndNotEmpty()
    {
        Should.Throw<ArgumentException>(() => new DataSchema([new("a"), new("b"), new("a", DType.Int32)])).Message.ShouldContain("'a'");
        new DataSchema([new("a"), new("A")]).Columns.Count.ShouldBe(2);
        Should.Throw<ArgumentException>(() => new ColumnSchema(""));
        Should.Throw<ArgumentException>(() => new ColumnSchema(" "));
    }

    [Fact]
    public void ElementType_MustBeInTheList()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new ColumnSchema("x", (DType)99));
    }

    [Fact]
    public void Lookup_FindsAColumnByItsExactName()
    {
        var schema = Table.Schema;

        schema["isActive"].ShouldBe(new ColumnSchema("isActive", DType.Boolean));
        schema.TryGet("spectrum", out var spectrum).ShouldBeTrue();
        spectrum.ShouldBe(new ColumnSchema("spectrum", shape: [3]));
        schema.TryGet("Speed", out _).ShouldBeFalse();
        Should.Throw<KeyNotFoundException>(() => schema["Speed"]).Message.ShouldContain("'Speed'");
    }

    [Fact]
    public void Select_KeepsTheRequestedOrder()
    {
        var schema = Table.Schema;

        schema.Select("isActive", "speed").ShouldBe(new DataSchema([new("isActive", DType.Boolean), new("speed")]));
        schema.Select().ShouldBe(new DataSchema([]));
        Should.Throw<KeyNotFoundException>(() => schema.Select("speed", "missing")).Message.ShouldContain("'missing'");
        Should.Throw<ArgumentException>(() => schema.Select("speed", "speed")).Message.ShouldContain("'speed'");
    }

    [Fact]
    public void Matching_AllowsMoreColumnsAndAnotherOrder()
    {
        var required = new DataSchema([new("isActive", DType.Boolean), new("speed")]);

        required.Matches(Table).ShouldBeTrue();
        required.FindMismatches(Table).ShouldBe([]);
        Should.NotThrow(() => required.ThrowIfMismatched(Table));
        new DataSchema([]).Matches(new DataFrame([])).ShouldBeTrue();
    }

    [Fact]
    public void Mismatches_NameEveryUnsuitableColumn()
    {
        var required = new DataSchema(
        [
            new("temperature"),
            new("speed", DType.Int32),
            new("isActive", DType.Boolean),
            new("spectrum", shape: [4])
        ]);

        required.Matches(Table).ShouldBeFalse();
        required.FindMismatches(Table).ShouldBe(
        [
            "Column 'temperature' is missing.",
            "Column 'speed' must have one Int32 per row, but has one Float64 per row.",
            "Column 'spectrum' must have a Float64 array of shape [4] per row, but has a Float64 array of shape [3] per row."
        ]);
        var newRows = Table;
        var error = Should.Throw<ArgumentException>(() => required.ThrowIfMismatched(newRows));
        error.ParamName.ShouldBe(nameof(newRows));
        required.FindMismatches(Table).ShouldAllBe(mismatch => error.Message.Contains(mismatch));
    }

    [Fact]
    public void ACategoryColumn_ListsItsCategories()
    {
        var column = new ColumnSchema("machine", ["lathe", "mill"]);

        column.DType.ShouldBe(DType.Category);
        column.Categories.ShouldBe(["lathe", "mill"]);
        new CategoricalSeries("machine", ["mill", "lathe"]).Schema.ShouldBe(column);
        new ColumnSchema("machine", ["mill", "lathe"]).ShouldNotBe(column);
        new ColumnSchema("machine", ["lathe"]).ShouldNotBe(column);
        new ColumnSchema("machine", DType.Category).ShouldNotBe(column);
        new ColumnSchema("speed").Categories.ShouldBeEmpty();
    }

    [Fact]
    public void Categories_MustBeUniqueAndNotEmpty()
    {
        Should.Throw<ArgumentException>(() => new ColumnSchema("machine", (string[])[])).Message.ShouldContain("at least one");
        Should.Throw<ArgumentException>(() => new ColumnSchema("machine", ["mill", "\t"])).Message.ShouldContain("empty category");
        Should.Throw<ArgumentException>(() => new ColumnSchema("machine", ["mill", "mill"])).Message.ShouldContain("'mill' more than once");
        Should.Throw<ArgumentException>(() => new ColumnSchema("machine", DType.Category, [2])).ParamName.ShouldBe("shape");
    }

    [Fact]
    public void Matching_AllowsFewerCategoriesInAnyOrder_ButNoUnknownOne()
    {
        var schema = new DataSchema([new("machine", ["lathe", "mill", "press"])]);

        schema.Matches(WithCategories("press", "lathe")).ShouldBeTrue();
        // An unknown category counts also without a row.
        schema.FindMismatches(WithCategories("mill", "saw")).ShouldBe(["Column 'machine' has the unknown category 'saw'."]);
        new DataSchema([new("machine", DType.Category)]).Matches(WithCategories("saw")).ShouldBeTrue();
        schema.FindMismatches(new DataFrame([new Series<string>("machine", ["mill"])]))
            .ShouldBe(["Column 'machine' must have one Category per row, but has one String per row."]);

        static DataFrame WithCategories(params string[] categories) => new([new CategoricalSeries("machine", [categories[0]], categories)]);
    }

    // One element per row does not make a vector of length one a scalar.
    [Fact]
    public void AVectorOfLengthOne_DoesNotMatchAScalar()
    {
        var vector = new DataFrame([Series.FromRows("x", [[1.0]])]);
        var scalar = new DataFrame([new Series<double>("x", [1.0])]);

        scalar.Schema.Matches(vector).ShouldBeFalse();
        vector.Schema.Matches(scalar).ShouldBeFalse();
        scalar.Schema.FindMismatches(vector)
            .ShouldBe(["Column 'x' must have one Float64 per row, but has a Float64 array of shape [1] per row."]);
    }
}
