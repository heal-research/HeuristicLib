namespace HEAL.HeuristicLib.Tests.MachineLearning.Data;

public sealed class CategoricalSeriesTests
{
    [Fact]
    public void WithoutAList_TheCategoriesAreTheDifferentValuesInOrdinalOrder()
    {
        var machine = new CategoricalSeries("machine", ["mill", "lathe", "Mill", "mill", "ähre"]);

        machine.Name.ShouldBe("machine");
        machine.Count.ShouldBe(5);
        machine.DType.ShouldBe(DType.Category);
        machine.IsScalar.ShouldBeTrue();
        machine.Categories.ShouldBe(["Mill", "lathe", "mill", "ähre"]);
        machine.Codes.ToArray().ShouldBe([2, 1, 0, 2, 3]);
        Enumerable.Range(0, 5).Select(machine.GetCategory).ShouldBe(["mill", "lathe", "Mill", "mill", "ähre"]);
        Should.Throw<ArgumentOutOfRangeException>(() => machine.GetCategory(5)).ParamName.ShouldBe("row");
        Should.Throw<ArgumentOutOfRangeException>(() => machine.GetCategory(-1)).ParamName.ShouldBe("row");
    }

    [Fact]
    public void AGivenList_KeepsItsOrderAndCategoriesWithoutARow()
    {
        var categories = new List<string> { "press", "lathe", "mill" };
        var machine = new CategoricalSeries("machine", ["mill", "press"], categories);
        categories.Clear();

        machine.Categories.ShouldBe(["press", "lathe", "mill"]);
        machine.Codes.ToArray().ShouldBe([2, 0]);
    }

    [Fact]
    public void AValueOutsideTheList_IsNamedWithItsRow()
    {
        var error = Should.Throw<ArgumentException>(() => new CategoricalSeries("machine", ["mill", "saw"], ["mill"]));

        error.Message.ShouldStartWith("Value 'saw' in row 1 is not a category of column 'machine'.");
        error.ParamName.ShouldBe("values");
    }

    [Fact]
    public void Names_MustBeUniqueAndNotEmpty()
    {
        Should.Throw<ArgumentException>(() => new CategoricalSeries("machine", ["mill", ""])).ParamName.ShouldBe("values");
        Should.Throw<ArgumentException>(() => new CategoricalSeries("machine", [], ["mill", " "])).ParamName.ShouldBe("categories");
        Should.Throw<ArgumentException>(() => new CategoricalSeries("machine", [], ["mill", "press", "mill"])).Message.ShouldContain("'mill'");
        Should.Throw<ArgumentException>(() => new CategoricalSeries(" ", ["mill"]));
    }

    [Fact]
    public void SelectedRows_KeepAllCategories()
    {
        var machine = new CategoricalSeries("machine", ["mill", "lathe", "press", "lathe"]);

        var selected = machine.SelectRows([2, 0], firstRow: 1).ShouldBeOfType<CategoricalSeries>();

        selected.Categories.ShouldBe(machine.Categories);
        selected.Codes.ToArray().ShouldBe([0, 0]);
        selected.Schema.ShouldBe(machine.Schema);
        machine.SelectRows([]).Schema.ShouldBe(machine.Schema);
    }

    [Fact]
    public void OtherReaders_AreToldToReadCategories()
    {
        var table = new DataFrame([new CategoricalSeries("machine", ["mill"])]);

        Should.Throw<InvalidOperationException>(() => table.Get<int>("machine")).Message
            .ShouldBe("Series 'machine' has categories, not elements of type Int32. Read it as a CategoricalSeries.");
        Should.Throw<InvalidOperationException>(() => table["machine"].GetValues<string>());
        Should.Throw<InvalidOperationException>(() => table["machine"].GetValue(0));
        table.TryGet<string>("machine", out _).ShouldBeFalse();
        table.TryGetArray<int>("machine", out _).ShouldBeFalse();
    }

    [Fact]
    public void AColumnWithoutRowsAndCategories_IsAllowed()
    {
        var machine = new CategoricalSeries("machine", []);

        machine.Count.ShouldBe(0);
        machine.Categories.ShouldBeEmpty();
        machine.Schema.ShouldBe(new ColumnSchema("machine", DType.Category));
    }

    [Fact]
    public void ToCodes_FollowsTheOrderOfAnotherList()
    {
        var machine = new CategoricalSeries("machine", ["b", "a", "c", "b"], ["a", "b", "c"]);

        machine.ToCodes(["c", "x", "a", "b"]).GetValues().ToArray().ShouldBe([3, 2, 0, 3]);
        machine.ToCodes(["a", "b", "c"]).GetValues().ToArray().ShouldBe([1, 0, 2, 1]);
    }
}
