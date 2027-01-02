using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Docs.Domains;

public sealed class CategoryDocumentationSpecs
{
    private static readonly DataFrame Table = new(
    [
        new CategoricalSeries("machine", ["mill", "lathe", "press", "mill"]),
        new Series<double>("speed", [1.0, 2.0, 3.0, 4.0])
    ]);

    [Fact]
    public void AColumnHoldsCategories()
    {
        #region category-column
        var machine = new CategoricalSeries("machine", ["mill", "lathe", "mill"]);
        // With a list, a category can be known before it has a row.
        var later = new CategoricalSeries("machine", ["mill"], categories: ["lathe", "mill", "press"]);

        var first = machine.GetCategory(0);
        var categories = machine.Categories;
        #endregion category-column

        first.ShouldBe("mill");
        categories.ShouldBe(["lathe", "mill"]);
        later.Categories.ShouldBe(["lathe", "mill", "press"]);
    }

    [Fact]
    public void AFileIsReadWithCategories()
    {
        var path = Path.GetTempFileName();
        var newPath = Path.GetTempFileName();
        File.WriteAllLines(path, ["order,machine,color,speed", "7,mill,red,1", "8,lathe,blue,2", "9,mill,red,3"]);
        File.WriteAllLines(newPath, ["speed,color,machine,order", "4,blue,lathe,10"]);

        try
        {
            #region csv-columns
            // The types of the other columns, here "order", come from the values.
            var training = DataFrame.ReadCsv(path, columns:
            [
                new("speed"),
                new("machine", DType.Category),
                new("color", ["blue", "green", "red"])
            ]);

            // The model does not read the column "order".
            var newRows = DataFrame.ReadCsv(newPath, training.Schema.Select("machine", "color", "speed"));
            #endregion csv-columns

            training.Schema.Columns.ShouldBe(
                [new("order", DType.Int32), new("machine", ["lathe", "mill"]), new("color", ["blue", "green", "red"]), new("speed")]);
            newRows.Schema.Columns.ShouldBe([new("machine", ["lathe", "mill"]), new("color", ["blue", "green", "red"]), new("speed")]);
        }
        finally
        {
            File.Delete(path);
            File.Delete(newPath);
        }
    }

    [Fact]
    public void AFormulaHasANumberForEachCategory()
    {
        var table = Table;

        #region number-by-category
        var machine = table.Schema["machine"];
        var slope = Parameter("a", by: machine, start: [("lathe", 1.2), ("mill", 0.8), ("press", 1.0)]);

        var formula = (slope * Variable("speed") + Parameter(by: machine, start: 0.0)).Build();
        var changed = formula.WithParameter("a[press]", 2.5);
        #endregion number-by-category

        changed.Evaluate<double>(table).GetValues().ToArray().ShouldBe([0.8, 2.4, 7.5, 3.2]);
        // The page tells both.
        changed.Length.ShouldBe(7);
        changed.GetParameters().Count.ShouldBe(6);
    }

    [Fact]
    public void AFormulaChoosesByCategory()
    {
        var table = Table;
        var machine = table.Schema["machine"];

        #region switch-category
        var speed = Variable("speed");

        // A fixed number for each category
        var power = Constant(by: machine, [("lathe", 7.5), ("mill", 11.0), ("press", 30.0)]);

        // A formula for some categories
        var wear = Switch(Variable("machine"), [("press", Square(speed)), ("mill", speed)], otherwise: Constant(0.0));
        #endregion switch-category

        power.Build().Evaluate<double>(table).GetValues().ToArray().ShouldBe([11.0, 7.5, 30.0, 11.0]);
        wear.Build().Evaluate<double>(table).GetValues().ToArray().ShouldBe([1.0, 0.0, 9.0, 4.0]);
    }

    [Fact]
    public void ASearchSpaceListsItsSymbols()
    {
        var table = Table;

        #region category-symbols
        var machine = table.Schema["machine"];
        var positive = Symbols.Parameter(new UniformDoubleDistribution(0.0, 1.0), minimum: 0.0);

        var searchSpace = new ExpressionTreeSearchSpace(
            inputs: table.Schema,
            symbols:
            [
                .. Symbols.DefaultOperations,
                Symbols.Variable(["machine", "speed"]),
                Symbols.Parameter(by: machine),
                Symbols.Parameter("wear", by: machine, positive),
                Symbols.Constant("power", by: machine, [("lathe", 7.5), ("mill", 11.0), ("press", 30.0)])
            ]);
        #endregion category-symbols

        (Parameter("wear", by: machine, start: 1.0) * Variable("speed")).TryBuild(searchSpace, out _).ShouldBeTrue();
        searchSpace.FindProblems().ShouldBeEmpty();
    }

    [Fact]
    public void APredictorReadsCategories()
    {
        var trainingInputs = Table;
        var testInputs = new DataFrame([new Series<double>("speed", [5.0]), new CategoricalSeries("machine", ["press"])]);
        var expression = (Parameter(by: Table.Schema["machine"], start: [("lathe", 1.0), ("mill", 2.0), ("press", 3.0)]) * Variable("speed")).Build();

        #region category-regressor
        var regressor = expression.ToRegressor(schema: trainingInputs.Schema);
        Series<double> predictions = regressor.Predict(testInputs);
        #endregion category-regressor

        predictions.GetValues().ToArray().ShouldBe([15.0]);
    }

    [Fact]
    public void AFunctionSharesItsParameters()
    {
        #region shared-function
        var line = Symbols.Define("line", x => Parameter("slope", 1.0) * x + Parameter("offset", 0.0), sharesParameters: true);

        var formula = (line.Call(Variable("x")) * line.Call(Variable("y"))).Build();
        var changed = formula.WithParameter("line[slope]", 2.0);
        #endregion shared-function

        changed.GetParameters().Select(parameter => parameter.Name).ShouldBe(["line[slope]", "line[offset]"]);
        var table = new DataFrame([new Series<double>("x", [3.0]), new Series<double>("y", [5.0])]);
        changed.Evaluate<double>(table).GetValue(0).ShouldBe(60.0);
    }

    [Fact]
    public void AnOwnSymbolChoosesByCategory()
    {
        #region call-own-switch
        var isCutting = new CuttingSymbol();
        var formula = If(isCutting.Call(Variable("machine")), Variable("speed"), Constant(0.0)).Build();
        #endregion call-own-switch

        formula.Evaluate<double>(Table).GetValues().ToArray().ShouldBe([1.0, 2.0, 0.0, 4.0]);
    }
}

#region own-switch
/// <summary>Tells for each row whether the machine cuts.</summary>
public sealed record CuttingSymbol() : FunctionSymbol("is_cutting", arity: 1)
{
    protected override void Emit(IExpressionEmitter emitter)
    {
        emitter.EmitChild(0);
        emitter.EmitConstant(true);
        emitter.EmitConstant(true);
        emitter.EmitConstant(false);
        emitter.EmitSwitch(["lathe", "mill"], hasOtherwise: true);
    }
}
#endregion own-switch
