using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Categories;

public sealed class CategoryTextTests
{
    private static readonly ColumnSchema Machine = new("machine", ["lathe", "mill"]);

    // Everything that means something in one of the texts, and names that look like something else.
    internal static readonly string[] DifficultNames =
    [
        "two words", " a ", "it's", "\"quoted\"", "`", "``", "a,b", "a:b", ":", "a\\b", "\\", "line\nbreak", "two\r\nlines\r\n", "tab\t", "\0", "a\u2028b",
        "größe", "日本", "😀", "-1", "1.5", "NaN", "true", "None", "{x}", "{0}", "$x", "a)b", "a]", "param", "otherwise", "machine"
    ];

    [Fact]
    public void ANumberForEachCategory_IsWrittenOutInCode()
    {
        var formula = (Parameter("a", by: Machine, start: [("lathe", 1.25), ("mill", 0.5)]) * Variable("speed")).Build();

        formula.ToInfixString().ShouldBe("(a(machine, 1.25, 0.5) * speed)");
        formula.ToPythonString().ShouldBe("({\"lathe\": 1.25, \"mill\": 0.5}[machine] * speed)");
        formula.ToCSharpString().ShouldBe(
            "((machine switch { \"lathe\" => 1.25, \"mill\" => 0.5, _ => throw new ArgumentException(\"Unknown category.\") }) * speed)");
        formula.ToLatexString().ShouldBe(
            @"(\begin{cases} 1.25 & \mathrm{machine} = \mathrm{lathe} \\ 0.5 & \mathrm{machine} = \mathrm{mill} \end{cases} \cdot \mathrm{speed})");
    }

    // Python would otherwise calculate the logarithm also for a mill, for which x can be negative.
    [Fact]
    public void Calculations_RunOnlyForTheirCategoryInPython()
    {
        var formula = Switch(Variable("machine"), [("lathe", Log(Variable("x")))], otherwise: Constant(0.0)).Build();

        formula.ToPythonString().ShouldBe("{\"lathe\": lambda: math.log(x)}.get(machine, lambda: 0.0)()");
        formula.ToCSharpString().ShouldBe("(machine switch { \"lathe\" => Math.Log(x), _ => 0.0 })");
        formula.ToLatexString().ShouldBe(@"\begin{cases} \log\left(\mathrm{x}\right) & \mathrm{machine} = \mathrm{lathe} \\ 0 & \mathrm{otherwise} \end{cases}");
    }

    [Fact]
    public void AFunctionThatContainsASwitch_IsWrittenOutWithItsArgumentsAndValues()
    {
        var line = Symbols.Define("line", x => (Parameter("slope", 2.0) * x) + Parameter("offset", 1.0));
        var choice = Symbols.Define("choice", (category, x) => Parameter("scale", 3.0) * Switch(category, ("lathe", line.Call(x)), ("mill", x)));
        var formula = choice.Call(Variable("machine"), Sin(Variable("x"))).Build();

        formula.ToCSharpString().ShouldBe(
            "(3.0 * (machine switch { \"lathe\" => line(Math.Sin(x), 2.0, 1.0), \"mill\" => Math.Sin(x), _ => throw new ArgumentException(\"Unknown category.\") }))");
    }

    // Each level calls both functions of the one below, so looking into every call would never end.
    [Fact]
    public void NestedFunctionsWithoutASwitch_AreCalled()
    {
        var (f, g) = (Symbols.Define("f", x => x + x), Symbols.Define("g", x => Sin(x)));
        for (var level = 0; level < 60; level++)
        {
            var (innerF, innerG) = (f, g);
            (f, g) = (Symbols.Define("f", x => innerF.Call(innerG.Call(x))), Symbols.Define("g", x => innerG.Call(innerF.Call(x))));
        }

        f.Call(Variable("x")).Build().ToPythonString().ShouldBe("f(x)");
    }

    // A choice between numbers has no parentheses, but it throws for an unknown category as well.
    [Fact]
    public void AChoiceInsideAnother_RunsOnlyForItsCategoryInPython()
    {
        var inner = Switch(Variable("color"), ("red", Constant(1.0)), ("blue", Constant(-2.0)));

        Switch(Variable("machine"), ("lathe", inner), ("mill", Constant(3.0))).Build().ToPythonString()
            .ShouldBe("{\"lathe\": lambda: {\"red\": 1.0, \"blue\": -2.0}[color], \"mill\": lambda: 3.0}[machine]()");
        Switch(Variable("machine"), [("lathe", Variable("v")[0])], otherwise: Constant(3.0)).Build().ToPythonString()
            .ShouldBe("{\"lathe\": lambda: v[0]}.get(machine, lambda: 3.0)()");
        Switch(Variable("machine"), [("lathe", Variable("NaN"))], otherwise: Constant(3.0)).Build().ToPythonString()
            .ShouldBe("{\"lathe\": lambda: NaN}.get(machine, lambda: 3.0)()");
    }

    [Fact]
    public void TheNameOfASwitch_TellsItsListFromEveryOther()
    {
        FunctionSymbol[] symbols =
        [
            Symbols.Switch(["a", "otherwise"]), Symbols.Switch(["a"], hasOtherwise: true), Symbols.Switch(["a, b", "c"]), Symbols.Switch(["a", "b, c"]),
            Symbols.Switch(["a\", \"b"]), Symbols.Switch(["a", "b"]), Symbols.Switch(["a\\"]), Symbols.Switch(["a\\\\"]), Symbols.Switch(["a\\\""]), Symbols.Switch(["a\""])
        ];

        symbols.Select(symbol => symbol.Name).ShouldBeUnique();
        symbols[1].Name.ShouldBe("switch[\"a\", otherwise]");
    }

    [Fact]
    public void DifficultNames_AreReadBack()
    {
        var column = new ColumnSchema("machine", DifficultNames);
        (string, double)[] numbers = [.. DifficultNames.Index().Select(entry => (entry.Item, (double)entry.Index))];
        var space = new ExpressionTreeSearchSpace(
            maximumLength: 100,
            inputs: new DataSchema([column]),
            symbols: [Symbols.Addition, Symbols.Variable(["machine"]), Symbols.Parameter(by: column), Symbols.Parameter("a", by: column), Symbols.Switch(DifficultNames), Symbols.Constant("c", by: column, numbers), Symbols.Constant(1.0)]);
        var formula = (Parameter(by: column, start: numbers) + Parameter("a", by: column, start: numbers) + Constant(by: column, numbers, "c")
            + Switch(Variable("machine"), [.. DifficultNames.Select(name => (name, Constant(1.0)))])).Build(space);

        InfixExpressionParser.Parse(formula.ToInfixString(InfixConstantNotation.MarkAll), space).ShouldBe(formula);
    }
}
