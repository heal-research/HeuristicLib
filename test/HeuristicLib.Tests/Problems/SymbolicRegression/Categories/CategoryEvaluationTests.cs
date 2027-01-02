using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Categories;

public sealed class CategoryEvaluationTests
{
    private static readonly ColumnSchema Machine = new("machine", ["lathe", "mill", "press"]);

    private static readonly DataFrame Table = new(
    [
        new CategoricalSeries("machine", ["mill", "press", "mill", "lathe"], [.. Machine.Categories]),
        new Series<double>("speed", [1.0, 2.0, 3.0, 4.0]),
        new Series<int>("count", [5, 6, 7, 8]),
        new Series<bool>("wet", [true, true, false, false]),
        Series.FromRows("v", [[1.0, 2.0], [3.0, 4.0], [5.0, 6.0], [7.0, 8.0]])
    ]);

    private static readonly ExpressionTree ByMachine = Parameter("a", by: Machine, start: [("press", 300.0), ("lathe", 1.0), ("mill", 20.0)]).Build();

    public static TheoryData<string, double[]> Formulas => new()
    {
        { "a number for each category", [20.0, 300.0, 20.0, 1.0] },
        { "a constant for each category", [2.5, 3.5, 2.5, 1.5] },
        { "a calculation for each category", [2.0, 7.0, 6.0, 5.0] },
        { "otherwise", [0.5, 2.0, 0.5, 0.5] },
        { "in another order", [2.0, 3.0, 2.0, 1.0] },
        { "only one branch is calculated", [20.0, 2.0, 20.0, 1.0] },
        { "truth values", [1.0, 1.0, 0.0, 1.0] },
        { "in a branch", [-20.0, 300.0, 20.0, 1.0] },
        { "with arrays", [60.0, 2100.0, 220.0, 15.0] }
    };

    [Theory]
    [MemberData(nameof(Formulas))]
    public void EachRow_GetsTheValueOfItsCategory(string description, double[] expected)
    {
        var (machine, speed) = (Variable("machine"), Variable("speed"));
        var a = Parameter("a", by: Machine, start: [("lathe", 1.0), ("mill", 20.0), ("press", 300.0)]);
        var formula = description switch
        {
            "a number for each category" => a,
            "a constant for each category" => Constant(by: Machine, [("mill", 2.5), ("press", 3.5), ("lathe", 1.5)]),
            // An integer and numbers together are numbers.
            "a calculation for each category" => Switch(machine, ("lathe", speed + Constant(1.0)), ("mill", Constant(2.0) * speed), ("press", Variable("count") + Constant(1))),
            "otherwise" => Switch(machine, [("press", speed)], otherwise: Constant(0.5)),
            "in another order" => ToFloat64(Switch(machine, ("press", Constant(3)), ("mill", Constant(2)), ("lathe", Constant(1)))),
            // The conversion of the speed 2.5 and more would fail here.
            "only one branch is calculated" => Switch(machine, ("press", ToFloat64(ToInt32(Switch(machine, [("press", speed)], otherwise: Constant(double.NaN))))), ("mill", a), ("lathe", a)),
            "truth values" => ToFloat64(Switch(machine, [("mill", Variable("wet"))], otherwise: Constant(true))),
            "in a branch" => If(speed > Constant(1.5), a, Negate(a)),
            _ => Sum(a * Variable("v"))
        };

        formula.Build().EvaluateNumbers(Table).ShouldBe(expected);
    }

    [Fact]
    public void ATable_CanNumberTheCategoriesDifferentlyOrKnowFewer()
    {
        var table = new DataFrame([new CategoricalSeries("machine", ["press", "lathe", "press"], ["press", "lathe"])]);

        foreach (var schema in (DataSchema[])[Table.Schema, table.Schema])
            ByMachine.Compile(schema).Evaluate<double>(table).GetValues().ToArray().ShouldBe([300.0, 1.0, 300.0]);
        ByMachine.Compile(Table.Schema).Evaluate<double>(new DataFrame([new CategoricalSeries("machine", [], ["mill"])])).Count.ShouldBe(0);
    }

    // Even without such a row, because the table says that there can be one.
    [Fact]
    public void ACategoryThatTheSchemaOfTheFormulaDoesNotList_IsNamed()
    {
        var table = new DataFrame([new CategoricalSeries("machine", ["press"], ["press", "drill"])]);
        var withOtherwise = Switch(Variable("machine"), [("press", Constant(1.0))], otherwise: Constant(0.0)).Build();

        foreach (var formula in (ExpressionTree[])[ByMachine, withOtherwise])
            Should.Throw<ArgumentException>(() => formula.Compile(Table.Schema).Evaluate<double>(table)).Message.ShouldContain("Column 'machine' has the unknown category 'drill'.");
        withOtherwise.EvaluateNumbers(table).ShouldBe([1.0]);
    }

    public static TheoryData<string, string> Mistakes => new()
    {
        { "complete formula", "The expression gives a category. Choose a value for each category with Switch." },
        { "calculation", "'+' cannot calculate with Category and Float64. Choose a value for each category with Switch." },
        { "comparison", "'equal' cannot calculate with Category and Category. Choose a value for each category with Switch." },
        { "conversion", "'toInt32' cannot calculate with Category. Choose" },
        { "condition", "'if' cannot calculate with Boolean and Category and Category. Choose" },
        { "missing category", "'switch[\"lathe\"]' has no value for the category 'mill'." },
        { "number instead of category", "needs a category by which it chooses a value, not Float64." },
        { "array", "chooses one number or one Boolean value for each row, not Float64[2]." },
        { "number and truth value", "cannot choose from Boolean and Float64. Convert the Boolean values" }
    };

    [Theory]
    [MemberData(nameof(Mistakes))]
    public void WrongUses_AreExplained(string mistake, string message)
    {
        var (machine, speed) = (Variable("machine"), Variable("speed"));
        var formula = mistake switch
        {
            "complete formula" => machine,
            "calculation" => machine + speed,
            "comparison" => Equal(machine, machine),
            "conversion" => ToInt32(machine),
            "condition" => If(Variable("wet"), machine, machine),
            "missing category" => Switch(machine, ("lathe", speed)),
            "number instead of category" => Switch(speed, ("lathe", speed)),
            "array" => Switch(machine, [("lathe", Variable("v"))], otherwise: speed),
            _ => Switch(machine, [("lathe", Variable("wet"))], otherwise: speed)
        };

        Should.Throw<InvalidOperationException>(() => formula.Build().Compile(Table.Schema)).Message.ShouldContain(message);
        new ExpressionTreeSearchSpace(inputs: Table.Schema, symbols: [.. formula.Build().TraversePreOrder().Select(node => node.Symbol).Distinct()])
            .Contains(formula.Build()).ShouldBeFalse();
    }

    [Fact]
    public void ACompiledFormula_TellsWhichColumnsItNeeds()
    {
        var compiled = (Variable("speed") * ByMachineDraft()).Build().Compile(Table.Schema);

        compiled.RequiredInputs.ShouldBe(new DataSchema([new ColumnSchema("speed"), Machine]));
        compiled.ResultType.ShouldBe(new ExpressionType());
        compiled.ToString().ShouldBe("(speed * switch(machine, 1, 20, 300))");

        static ExpressionDraft ByMachineDraft() => Constant(by: Machine, [("lathe", 1.0), ("mill", 20.0), ("press", 300.0)]);
    }

    [Theory]
    [InlineData("lathe", "'mill' of column 'machine' has no number")]
    [InlineData("lathe,mill,press,drill", "'drill' is no category of column 'machine'")]
    [InlineData("lathe,mill,press,mill", "'mill' of column 'machine' has more than one number")]
    public void AListOfNumbers_MustHaveEachCategoryOnce(string categories, string message)
    {
        (string, double)[] numbers = [.. categories.Split(',').Select(category => (category, 1.0))];

        foreach (var create in (Func<ExpressionDraft>[])[() => Parameter(by: Machine, start: numbers), () => Parameter("a", by: Machine, start: numbers), () => Constant(by: Machine, numbers)])
            Should.Throw<ArgumentException>(create).Message.ShouldContain(message);
    }

    [Fact]
    public void ADeclaration_NeedsCategories()
    {
        foreach (var create in (Func<ExpressionDraft>[])[
            () => Parameter(by: new("x")), () => Parameter("a", by: new("x"), start: 1.0, minimum: 2.0), () => Parameter(by: new("x"), start: [("mill", 1.0)]),
            () => Constant(by: new("x"), [("mill", 1.0)]), () => Constant(by: new("x"), [])])
        {
            var exception = Should.Throw<ArgumentException>(create);
            exception.Message.ShouldContain("Column 'x' lists no categories.");
            exception.ParamName.ShouldBe("by");
        }

        Should.Throw<ArgumentException>(() => Switch(Variable("machine"))).Message.ShouldContain("The switch needs at least one category.");
        Should.Throw<ArgumentException>(() => Switch(Variable("machine"), ("mill", Constant(1.0)), ("mill", Constant(2.0)))).Message.ShouldContain("The switch has the category 'mill' more than once.");
    }

    [Fact]
    public void Bounds_MustAllowTheStart()
    {
        Should.Throw<ArgumentException>(() => Parameter("a", by: Machine, start: [("lathe", 1.0), ("mill", 3.0), ("press", 1.0)], maximum: 2.0)).Message
            .ShouldContain("The number of category 'mill' of column 'machine' cannot start at 3. Its values are finite and at most 2.");
        foreach (var (minimum, maximum) in ((double?, double?)[])[(5.0, 6.0), (1.0, null), (null, -1.0), (0.1, 0.1)])
            Should.Throw<ArgumentException>(() => Parameter(by: Machine, minimum: minimum, maximum: maximum)).Message.ShouldContain("The numbers of column 'machine' start at random between -1 and 1, which the bounds do not allow.");
        Should.Throw<ArgumentException>(() => Parameter(by: Machine, minimum: 2.0, maximum: 1.0)).Message.ShouldContain("'machine'");

        Parameter(by: Machine, start: 5.5, minimum: 5.0, maximum: 6.0).Build().GetParameters<double>().GetValues().ShouldBe([5.5, 5.5, 5.5]);
        Parameter(by: Machine, minimum: 0.5).Build(RandomNumberGenerator.Create(1)).GetParameters<double>().GetValues().ShouldAllBe(value => value >= 0.5);
    }

    [Fact]
    public void ADraft_TellsNegativeZeroFromZero()
    {
        var (positive, negative) = (Parameter("a", by: Machine, start: 0.0), Parameter("a", by: Machine, start: -0.0));

        positive.ShouldNotBe(negative);
        negative.ShouldBe(Parameter("a", by: Machine, start: -0.0));
        Should.Throw<InvalidOperationException>(() => (positive + negative).Build());
    }

    [Fact]
    public void AWorkspace_IsNoWayToEvaluateCategories()
    {
        Should.Throw<NotSupportedException>(() => ExpressionInterpreter.GetWorkspaceLength(ByMachine.Compile(Table.Schema), Table)).Message.ShouldContain("categories");
    }

    /// <summary>Numbers by category equal a sum with one column of zeros and ones for each category.</summary>
    [Fact]
    public void RandomFormulas_EqualThoseWithIndicatorColumns()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var formulas = new IndicatorFormulas(seed, rowCount: 25);
            for (var i = 0; i < 25; i++)
            {
                var (byCategory, byIndicator) = formulas.CreateFormula();

                byCategory.EvaluateNumbers(formulas.Table).ShouldBe(byIndicator.EvaluateNumbers(formulas.Table), 1e-12, $"{byCategory.Length} nodes, seed {seed}, formula {i}");
            }
        }
    }
}
