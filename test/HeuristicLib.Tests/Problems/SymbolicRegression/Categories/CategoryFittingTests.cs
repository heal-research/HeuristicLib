using HEAL.HeuristicLib.Numerics.LeastSquares;
using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Categories;

public sealed class CategoryFittingTests
{
    private static readonly ColumnSchema Machine = new("machine", ["lathe", "mill", "press"]);

    private static readonly DataFrame Table = new(
    [
        new CategoricalSeries("machine", ["lathe", "mill", "lathe", "mill", "mill"], ["mill", "lathe", "press"]),
        new Series<double>("x", [1.0, 2.0, 3.0, 4.0, 6.0])
    ]);

    // The means of the targets 1 and 5, and of 2, 4 and 12.
    [Fact]
    public void WithoutAnythingElse_ANumberIsTheMeanOfItsRows()
    {
        var fitted = Fit(Parameter("a", by: Machine, start: 0.5), [1.0, 2.0, 5.0, 4.0, 12.0]);

        fitted.GetParameter<double>("a[lathe]").Value.ShouldBe(3.0, 1e-9);
        fitted.GetParameter<double>("a[mill]").Value.ShouldBe(6.0, 1e-9);
    }

    // No row can tell a better number for the press.
    [Fact]
    public void ACategoryWithoutARow_KeepsItsNumberAndChangesNoOther()
    {
        double[] targets = [3.0, 5.0, 7.0, 9.0, 14.0];
        var fitted = Fit(Parameter("a", by: Machine, start: 0.25) * Variable("x") + Parameter("b", 0.25), targets);
        var withoutPress = Fit(
            Switch(Variable("machine"), ("lathe", Parameter("lathe", 0.25)), ("mill", Parameter("mill", 0.25)), ("press", Constant(0.0))) * Variable("x") + Parameter("b", 0.25),
            targets);

        fitted.GetParameter<double>("a[press]").Value.ShouldBe(0.25);
        fitted.GetParameter<double>("a[lathe]").Value.ShouldBe(withoutPress.GetParameter<double>("lathe").Value, 1e-12);
        fitted.GetParameter<double>("a[mill]").Value.ShouldBe(withoutPress.GetParameter<double>("mill").Value, 1e-12);
        fitted.GetParameter<double>("b").Value.ShouldBe(withoutPress.GetParameter<double>("b").Value, 1e-12);
    }

    // The solver stops when a step is small for the size of the numbers. The mill has no row, so its number must not count.
    [Fact]
    public void AHugeNumberWithoutARow_DoesNotStopTheFit()
    {
        const double unused = 1e16;
        var lathe = new DataFrame([new CategoricalSeries("machine", ["lathe"], [.. Machine.Categories])]);
        var formula = Parameter("a", by: Machine, start: [("lathe", 0.0), ("mill", unused), ("press", -unused)], minimum: -unused).Build();

        var fitted = NumericParameterFitter.Fit(formula, new RegressionData(lathe, new Series<double>("y", [3.0])), 100, TestContext.Current.CancellationToken);

        fitted.GetParameters<double>().GetValues().ShouldBe([3.0, unused, -unused], 1e-9);
    }

    [Fact]
    public void RowsWithoutAnAdjustableNumber_ChangeNothing()
    {
        var formula = Switch(Variable("machine"), [("press", Parameter("a", 1.0))], otherwise: Variable("x")).Build();

        NumericParameterFitter.Fit(formula, new RegressionData(Table, new Series<double>("y", new double[5])), 100, TestContext.Current.CancellationToken).ShouldBe(formula);
    }

    [Fact]
    public void FixedNumbers_NeedNoSplitOfTheRows()
    {
        var formula = Constant(by: Machine, [("lathe", 1.0), ("mill", 2.0), ("press", 3.0)]) * Parameter("a", 1.0);

        formula.Build().CompileForFitting(Table).Program.ShouldNotBeNull();
        Fit(formula, [3.0, 6.0, 3.0, 6.0, 6.0]).GetParameter<double>("a").Value.ShouldBe(3.0, 1e-9);
    }

    /// <summary>
    /// Each row has the derivative of the number of its own category, as with one column of zeros and ones for each category.
    /// The solver gets the sums of products of these derivatives.
    /// </summary>
    [Fact]
    public void RandomFormulas_HaveTheDerivativesOfThoseWithIndicatorColumns()
    {
        var comparedCount = 0;
        for (var seed = 0; seed < 20; seed++)
        {
            var formulas = new IndicatorFormulas(seed, rowCount: 25);
            for (var i = 0; i < 25; i++)
            {
                var (byCategory, byIndicator) = formulas.CreateFormula();
                if (byCategory.CompileForFitting(formulas.Table).Parameters.IsEmpty)
                    continue;

                var description = $"{byCategory.Length} nodes, seed {seed}, formula {i}";
                var (expectedValues, expected) = CalculateDerivatives(byIndicator, formulas.Table);
                var (values, derivatives) = CalculateDerivatives(byCategory, formulas.Table);

                values.ShouldBe(expectedValues, 1e-12, description);
                foreach (var (parameter, column) in derivatives)
                    column.ShouldBe(expected[parameter], 1e-10, $"{description}, parameter {parameter}");

                expected.Where(entry => !derivatives.ContainsKey(entry.Key)).ShouldAllBe(entry => entry.Value.All(value => value == 0.0));
                comparedCount++;
            }
        }

        comparedCount.ShouldBeGreaterThan(300);
    }

    // The error has one lowest point here, so both forms must find the same numbers.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Fits_FindTheNumbersOfThoseWithIndicatorColumns(int seed)
    {
        var formulas = new IndicatorFormulas(seed, rowCount: 80);
        var (first, second) = (formulas.Columns[0], formulas.Columns[1]);
        var (x, z) = (Variable("x"), Variable("z"));
        var targets = new Series<double>("y", Enumerable.Range(0, 80).Select(_ => formulas.Draw()));
        var data = new RegressionData(formulas.Table, targets);
        var byCategory = Parameter("a", by: first, start: 0.1) + (Parameter("b", by: first, start: 0.2) * x)
            + (Parameter("c", by: second, start: 0.3) * z) + (Parameter("d", 0.4) * x * z);
        var byIndicator = Sum(first, "a", 0.1) + (Sum(first, "b", 0.2) * x) + (Sum(second, "c", 0.3) * z) + (Parameter("d", 0.4) * x * z);

        var actual = NumericParameterFitter.Fit(byCategory.Build(), data, 100, TestContext.Current.CancellationToken);
        var expected = NumericParameterFitter.Fit(byIndicator.Build(), data, 100, TestContext.Current.CancellationToken);

        // The columns a and c have no unique numbers together, so only the values of the formula count.
        actual.EvaluateNumbers(formulas.Table).ShouldBe(expected.EvaluateNumbers(formulas.Table), 1e-7);
        foreach (var category in first.Categories)
            actual.GetParameter<double>($"b[{category}]").Value.ShouldBe(expected.GetParameter<double>($"b_{category}").Value, 1e-7);
        actual.GetParameter<double>("d").Value.ShouldBe(expected.GetParameter<double>("d").Value, 1e-7);

        static ExpressionDraft Sum(ColumnSchema column, string name, double start) =>
            IndicatorFormulas.CreateSum(column, category => Parameter($"{name}_{category}", start));
    }

    // The same number comes from both columns and from an ordinary term, and its derivatives in a row add up.
    [Fact]
    public void ANumberSharedByTwoColumnsAndATerm_HasTheDerivativesOfThatWithIndicatorColumns()
    {
        var formulas = new IndicatorFormulas(seed: 0, rowCount: 40);
        var (first, second) = (formulas.Columns[0], formulas.Columns[1]);
        ExpressionDraft[] numbers = [Parameter("p", 0.5), Parameter("q", -0.7), Parameter("r", 1.2), Parameter("s", 0.3)];

        var (expectedValues, expected) = CalculateDerivatives(Create(ByIndicator).Build(), formulas.Table);
        var (values, derivatives) = CalculateDerivatives(Create(ByCategory).Build(), formulas.Table);

        values.ShouldBe(expectedValues, 1e-12);
        derivatives.Keys.ShouldBe(expected.Keys, ignoreOrder: true);
        foreach (var (parameter, column) in derivatives)
            column.ShouldBe(expected[parameter], 1e-12);

        ExpressionDraft Create(Func<ColumnSchema, ExpressionDraft> choose) =>
            (numbers[0] * Variable("z")) + (choose(first) * Variable("x")) + Sin(choose(second) * choose(first));

        ExpressionDraft ByCategory(ColumnSchema column) => Switch(Variable(column.Name), [.. column.Categories.Zip(numbers)]);

        ExpressionDraft ByIndicator(ColumnSchema column) =>
            IndicatorFormulas.CreateSum(column, category => numbers[column.Categories.Index().Single(entry => entry.Item == category).Index]);
    }

    // The derivatives of a add up to 1 and to 0.5. Squared on their own, or added in another order, they would lose it.
    [Theory]
    [InlineData(1e8, -99999999.0, 0.0)]
    [InlineData(1e16, -1e16, 0.5)]
    public void DerivativesOfOneNumberThatNearlyCancel_KeepTheirDifference(double first, double second, double third)
    {
        var columns = new[] { "first", "second", "third" }.Select(name => new ColumnSchema(name, Machine.Categories)).ToArray();
        var table = new DataFrame(columns.Select(column => new CategoricalSeries(column.Name, ["mill"], [.. column.Categories])));
        var terms = columns.Zip([first, second, third], (column, factor) => Constant(factor) * Parameter("a", by: column, start: 0.0)).ToArray();
        var data = new RegressionData(table, new Series<double>("y", [3.0]));

        var fitted = NumericParameterFitter.Fit((terms[0] + terms[1] + terms[2]).Build(), data, 100, TestContext.Current.CancellationToken);

        ((first + second + third) * fitted.GetParameter<double>("a[mill]").Value).ShouldBe(3.0, 1e-6);
    }

    // The same, but the functions and the branch hide how often the formula uses the number. Its derivative is 2 * 0.125.
    [Fact]
    public void DerivativesOfOneNumberInsideFunctionsAndABranch_KeepTheirDifference()
    {
        string[] names = ["first", "second", "third"];
        var table = new DataFrame(names.Select(name => new CategoricalSeries(name, ["mill"], [.. Machine.Categories])));
        var data = new RegressionData(table, new Series<double>("y", [3.0]));
        var difference = Symbols.Define("difference", (a, b) => a - b);
        var scaled = Symbols.Define("scaled", (a, b) => Constant(1e8) * difference.Call(a, b));
        var large = Constant(1e8) * scaled.Call(Choose("first"), Choose("second"));
        var small = Constant(0.125) * (Choose("third") + Parameter("p", 0.0));
        var formula = If(Constant(1.0) > Constant(0.0), large + small, Constant(0.0)).Build();

        var fitted = NumericParameterFitter.Fit(formula, data, 100, TestContext.Current.CancellationToken);

        (0.25 * fitted.GetParameter<double>("p").Value).ShouldBe(3.0, 1e-6);

        static ExpressionDraft Choose(string name) =>
            Switch(Variable(name), [("mill", Parameter("p", 0.0))], otherwise: Parameter("q", 0.0));
    }

    // The sign of zero decides here between -π and π.
    [Fact]
    public void ANumberOfMinusZero_KeepsItsSign()
    {
        var formulas = new IndicatorFormulas(seed: 0, rowCount: 5);
        var formula = (Atan2(Parameter(by: formulas.Columns[0], start: -0.0), Constant(-1.0)) + Parameter(by: formulas.Columns[1], start: 0.0)).Build();

        CalculateDerivatives(formula, formulas.Table).Values.ShouldBe(Enumerable.Repeat(-Math.PI, 5));
    }

    // Row by row: 5 + 2 * 1, 4 + 10 * 2, and then a alone.
    [Fact]
    public void Conditions_DivideTheRowsFurther()
    {
        var formula = If(
            Variable("x") > Constant(2.5), Parameter("a", by: Machine, start: 0.0),
            Parameter("b", by: Machine, start: 0.0) * Variable("x") + Parameter("a", by: Machine, start: 0.0));

        var fitted = Fit(formula, [7.0, 24.0, 5.0, 4.0, 4.0]);

        foreach (var (name, value) in ((string, double)[])[("a[lathe]", 5.0), ("a[mill]", 4.0), ("a[press]", 0.0), ("b[lathe]", 2.0), ("b[mill]", 10.0), ("b[press]", 0.0)])
            fitted.GetParameter<double>(name).Value.ShouldBe(value, 1e-7, name);
    }

    [Fact]
    public void AnOwnNumberForEachRow_FitsExactly()
    {
        var table = new DataFrame([new CategoricalSeries("c", Enumerable.Range(0, 200).Select(row => $"k{row}"))]);
        var data = new RegressionData(table, new Series<double>("y", Enumerable.Range(0, 200).Select(row => Math.Sin(row))));

        var fitted = NumericParameterFitter.Fit(Parameter("a", by: table.Schema["c"], start: 0.0).Build(), data, 50, TestContext.Current.CancellationToken);

        fitted.EvaluateNumbers(table).ShouldBe(data.Target.GetValues().ToArray(), 1e-7);
    }

    /// <summary>Returns the values and, for each fitted number, the derivatives of all rows.</summary>
    private static (double[] Values, Dictionary<int, double[]> Derivatives) CalculateDerivatives(ExpressionTree formula, DataFrame table)
    {
        var compiled = formula.CompileForFitting(table);
        compiled.TryCreateExecution(table, out var execution, out var used, out _).ShouldBeTrue();
        using (execution)
        {
            var (rowCount, count) = (table.RowCount, used.Count);
            double[] parameters = [.. used.Select(position => compiled.Parameters[position].Value)];
            var (values, jacobian) = (new double[rowCount], new double[count * rowCount]);
            execution.EvaluateWithJacobian(parameters, values, jacobian);
            double[][] columns = [.. jacobian.Chunk(rowCount)];
            if (execution is ILeastSquaresFunction blocks)
            {
                // Without targets, the gradient is the product with the values.
                var (outputs, gradient, matrix) = (new double[rowCount], new double[count], new double[count * count]);
                blocks.EvaluateSums(parameters, new double[rowCount], outputs, gradient, matrix);
                outputs.ShouldBe(values);
                gradient.ShouldBe(columns.Select(column => Multiply(column, values)).ToArray(), 1e-9);
                matrix.ShouldBe(columns.SelectMany(first => columns.Select(second => Multiply(first, second))).ToArray(), 1e-9);
            }

            return (values, used.Index().ToDictionary(entry => compiled.Parameters[entry.Item].Index, entry => columns[entry.Index]));
        }
    }

    private static double Multiply(double[] first, double[] second) => first.Zip(second, (left, right) => left * right).Sum();

    private static ExpressionTree Fit(ExpressionDraft formula, double[] targets)
    {
        return NumericParameterFitter.Fit(formula.Build(), new RegressionData(Table, new Series<double>("y", targets)), 100, TestContext.Current.CancellationToken);
    }
}
