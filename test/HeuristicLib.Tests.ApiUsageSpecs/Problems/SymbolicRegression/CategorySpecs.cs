using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.SymbolicRegression;

// Shows tables with categories and formulas that calculate differently for each of them.
public class CategorySpecs
{
    private static readonly DataFrame Table = new(
    [
        new CategoricalSeries("machine", ["mill", "lathe", "press", "mill"]),
        new Series<double>("speed", [1.0, 2.0, 3.0, 4.0])
    ]);

    private static readonly ColumnSchema Machine = Table.Schema["machine"];

    [Fact]
    public void ACategoryColumnIsReadFromAFile()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["machine,speed", "mill,1", "lathe,2"]);

        try
        {
            DataFrame.ReadCsv(path, columns: [new("machine", DType.Category)]).Schema["machine"].Categories.ShouldBe(["lathe", "mill"]);
            // The schema of other data reads the same columns with the same types and categories.
            DataFrame.ReadCsv(path, Table.Schema).Schema.ShouldBe(Table.Schema);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void EachCategoryHasANumberOfItsOwn()
    {
        Evaluate(Parameter(by: Machine, start: 1.0)).ShouldBe([1.0, 1.0, 1.0, 1.0]);
        Evaluate(Parameter(by: Machine, start: [("lathe", 1.0), ("mill", 2.0), ("press", 3.0)])).ShouldBe([2.0, 1.0, 3.0, 2.0]);
        Evaluate(Constant(by: Machine, [("lathe", 1.0), ("mill", 2.0), ("press", 3.0)])).ShouldBe([2.0, 1.0, 3.0, 2.0]);
        Parameter(by: Machine).Build(RandomNumberGenerator.Create(1)).GetParameters<double>().GetValues().ShouldAllBe(value => Math.Abs(value) <= 1.0);
    }

    [Fact]
    public void AllUsesOfANameShareTheirNumbers()
    {
        var a = Parameter("a", by: Machine, start: 1.0);
        var formula = (a * Variable("speed") + a).Build();

        var changed = formula.WithParameter("a[press]", 1.5);

        formula.GetParameters().Count.ShouldBe(3);
        changed.Evaluate<double>(Table).GetValues().ToArray().ShouldBe([2.0, 3.0, 6.0, 5.0]);
    }

    [Fact]
    public void EachCategoryHasAFormulaOfItsOwn()
    {
        var speed = Variable("speed");

        Evaluate(Switch(Variable("machine"), ("lathe", speed), ("mill", Square(speed)), ("press", Constant(0.0)))).ShouldBe([1.0, 2.0, 0.0, 16.0]);
        Evaluate(Switch(Variable("machine"), [("press", speed)], otherwise: Constant(0.0))).ShouldBe([0.0, 0.0, 3.0, 0.0]);
    }

    [Fact]
    public void FittingFindsEachNumber()
    {
        var formula = (Parameter("a", by: Machine, start: 1.0) * Variable("speed")).Build();
        var data = new RegressionData(Table, new Series<double>("y", [5.0, 6.0, 3.0, 20.0]));
        var problem = new SymbolicRegressionProblem(data, new ExpressionTreeSearchSpace(inputs: Table.Schema));

        var fitted = new NumericParameterFittingRefiner()
            .RefineCandidate(formula, RandomNumberGenerator.Create(1), problem.SearchSpace, problem, TestContext.Current.CancellationToken);

        fitted.GetParameters<double>().GetValues().ShouldBe([3.0, 5.0, 1.0], tolerance: 1e-7);
    }

    [Fact]
    public void AFormulaAcceptsTablesThatListTheirCategoriesDifferently()
    {
        var formula = Parameter(by: Machine, start: [("lathe", 1.0), ("mill", 2.0), ("press", 3.0)]).Build().Compile(Table.Schema);
        var known = new DataFrame([new CategoricalSeries("machine", ["press", "mill"])]);
        var unknown = new DataFrame([new CategoricalSeries("machine", ["saw"])]);

        formula.Evaluate<double>(known).GetValues().ToArray().ShouldBe([3.0, 2.0]);
        Should.Throw<ArgumentException>(() => formula.Evaluate<double>(unknown)).Message.ShouldContain("Column 'machine' has the unknown category 'saw'.");
    }

    [Fact]
    public void ASearchSpaceDeclaresNumbersByCategory()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            inputs: Table.Schema,
            symbols:
            [
                Symbols.Addition,
                Symbols.Parameter(by: Machine),
                Symbols.Parameter("a", by: Machine, Symbols.Parameter(new UniformDoubleDistribution(0.0, 5.0), minimum: 0.0)),
                Symbols.Constant("power", by: Machine, [("lathe", 7.5), ("mill", 11.0), ("press", 30.0)]),
                Symbols.Variable(["machine"])
            ]);

        (Parameter(by: Machine, start: 1.0) + Parameter("a", by: Machine, start: 2.0)).Build(searchSpace).GetParameters().Count.ShouldBe(6);
        Parameter("b", by: Machine, start: 1.0).TryBuild(searchSpace, out _).ShouldBeFalse();
        InfixExpressionParser.Parse("power(machine)", searchSpace).Evaluate<double>(Table).GetValues().ToArray().ShouldBe([11.0, 7.5, 30.0, 11.0]);
    }

    [Fact]
    public void AFunctionSharesItsParameters()
    {
        var line = Symbols.Define("line", x => Parameter("slope", 1.0) * x, sharesParameters: true);
        var formula = (line.Call(Variable("x")) + line.Call(Variable("y"))).Build();

        formula.GetParameters().ShouldHaveSingleItem().Name.ShouldBe("line[slope]");
    }

    private static double[] Evaluate(ExpressionDraft draft) => draft.Build().Evaluate<double>(Table).GetValues().ToArray();
}
