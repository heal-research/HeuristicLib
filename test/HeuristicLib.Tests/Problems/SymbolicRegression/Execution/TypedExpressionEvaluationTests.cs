using System.Buffers;
using System.Numerics.Tensors;
using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Checks the values of formulas with arrays, integers and Boolean values.</summary>
public sealed class TypedExpressionEvaluationTests
{
    private const int BlockRowCount = 4096;

    // The four raw values of a model on the mean of a spectrum and the temperature.
    [Theory]
    [InlineData(new[] { 0, 1, 2, 3 })]
    [InlineData(new[] { 2, 0, 3, 1 })]
    [InlineData(new[] { 1 })]
    [InlineData(new int[0])]
    public void MeanOfAVectorPlusANumber_DoesNotDependOnTheOtherRows(int[] rows)
    {
        double[][] spectra = [[0.0, 0.0], [0.0, 2.0], [0.0, 0.0], [0.0, 2.0]];
        double[] temperatures = [0.0, 0.0, 1.0, 1.0];
        double[] expected = [0.0, 1.0, 1.0, 2.0];
        var table = new DataFrame(
        [
            new Series<double>("spectrum", new NDArray<double>([rows.Length, 2], rows.SelectMany(row => spectra[row]).ToArray())),
            new Series<double>("t", rows.Select(row => temperatures[row]))
        ]);

        (Mean(Variable("spectrum")) + Variable("t")).Build().EvaluateNumbers(table).ShouldBe(rows.Select(row => expected[row]));
    }

    [Theory]
    [InlineData("column + row", new[] { 11.0, 21, 31, 12, 22, 32 })]
    [InlineData("row - column", new[] { 9.0, 19, 29, 8, 18, 28 })]
    [InlineData("matrix - row", new[] { -9.0, -18, -27, -6, -15, -24 })]
    [InlineData("matrix / column", new[] { 1.0, 2, 3, 2, 2.5, 3 })]
    [InlineData("one * matrix", new[] { 2.0, 4, 6, 8, 10, 12 })]
    [InlineData("matrix - fixed(1)", new[] { 0.0, 1, 2, 3, 4, 5 })]
    [InlineData("fixed(1) - matrix", new[] { 0.0, -1, -2, -3, -4, -5 })]
    [InlineData("matrix - sum(column)", new[] { -2.0, -1, 0, 1, 2, 3 })]
    [InlineData("sum(column) - matrix", new[] { 2.0, 1, 0, -1, -2, -3 })]
    // The left operand expands into a new place, and its old one is used again.
    [InlineData("((column + column) + (row + row)) - (one + one)", new[] { 18.0, 38, 58, 20, 40, 60 })]
    [InlineData("(column + column) + ((column + column) + (row + row))", new[] { 24.0, 44, 64, 28, 48, 68 })]
    public void Arrays_CombineAsInNumPy(string formula, double[] expected)
    {
        var table = new DataFrame(
        [
            new Series<double>("column", new NDArray<double>([1, 2, 1], [1.0, 2.0])),
            new Series<double>("row", new NDArray<double>([1, 3], [10.0, 20.0, 30.0])),
            new Series<double>("matrix", new NDArray<double>([1, 2, 3], [1.0, 2.0, 3.0, 4.0, 5.0, 6.0])),
            new Series<double>("one", new NDArray<double>([1, 1], [2.0]))
        ]);

        var result = InfixExpressionParser.Parse(formula).Evaluate<double>(table);

        result.ValueShape.ShouldBe([2, 3]);
        result.Data.AsSpan().ToArray().ShouldBe(expected);
    }

    [Fact]
    public void AMiddleDimension_ExpandsWithinEachRow()
    {
        var table = new DataFrame(
        [
            new Series<int>("a", new NDArray<int>([2, 2, 1, 2], [1, 2, 3, 4, 5, 6, 7, 8])),
            new Series<int>("b", new NDArray<int>([2, 3, 1], [10, 20, 30, 100, 200, 300]))
        ]);

        var result = (Variable("a") + Variable("b")).Build().Evaluate<int>(table);

        result.ValueShape.ShouldBe([2, 3, 2]);
        result.Data[..1].AsSpan().ToArray().ShouldBe([11, 12, 21, 22, 31, 32, 13, 14, 23, 24, 33, 34]);
        result.Data[1..].AsSpan().ToArray().ShouldBe([105, 106, 205, 206, 305, 306, 107, 108, 207, 208, 307, 308]);
    }

    [Fact]
    public void Integers_StayExactAndConvertWhereNeeded()
    {
        var table = new DataFrame([new Series<int>("n", [3, -4]), Series.FromRows("counts", [[1, 2], [3, 5]])]);

        InfixExpressionParser.Parse("cube(n) - abs(n) + square(n)").Evaluate<int>(table).GetValues().ToArray().ShouldBe([33, -52]);
        InfixExpressionParser.Parse("sum(counts) * fixed(int(2))").Evaluate<int>(table).GetValues().ToArray().ShouldBe([6, 16]);
        InfixExpressionParser.Parse("mean(counts)").EvaluateNumbers(table).ShouldBe([1.5, 4.0]);
        InfixExpressionParser.Parse("n / fixed(int(8))").EvaluateNumbers(table).ShouldBe([0.375, -0.5]);
    }

    [Fact]
    public void Conversions_ChangeTheTypeOnlyWhereTheyAreWritten()
    {
        var table = new DataFrame([new Series<double>("x", [-1.7, -0.0]), new Series<bool>("b", [true, false]), new Series<int>("n", [0, 7])]);

        InfixExpressionParser.Parse("toInt32(x)").Evaluate<int>(table).GetValues().ToArray().ShouldBe([-1, 0]);
        InfixExpressionParser.Parse("toBoolean(x)").Evaluate<bool>(table).GetValues().ToArray().ShouldBe([true, false]);
        InfixExpressionParser.Parse("toBoolean(n)").Evaluate<bool>(table).GetValues().ToArray().ShouldBe([false, true]);
        InfixExpressionParser.Parse("toFloat64(b) + x").EvaluateNumbers(table).ShouldBe([1.0 - 1.7, 0.0]);
        InfixExpressionParser.Parse("toInt32(b) + n").Evaluate<int>(table).GetValues().ToArray().ShouldBe([1, 7]);
        InfixExpressionParser.Parse("fixed(true)").Evaluate<bool>(table).GetValues().ToArray().ShouldBe([true, true]);
        InfixExpressionParser.Parse("b").Evaluate<bool>(table).GetValues().ToArray().ShouldBe([true, false]);
    }

    // rows: none, one, one block, one block and a row, several blocks and a rest
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(BlockRowCount)]
    [InlineData(BlockRowCount + 1)]
    [InlineData((3 * BlockRowCount) + 5)]
    public void EveryRow_IsCalculatedWhateverTheNumberOfBlocks(int rowCount)
    {
        var table = new DataFrame(
        [
            new Series<int>("n", Enumerable.Range(0, rowCount)),
            new Series<double>("v", new NDArray<double>([rowCount, 2], Enumerable.Range(0, 2 * rowCount).Select(value => (double)value).ToArray()))
        ]);

        // The elements of v in row n are 2n and 2n + 1.
        InfixExpressionParser.Parse("mean(v) + n * n").EvaluateNumbers(table)
            .ShouldBe(Enumerable.Range(0, rowCount).Select(n => (2.0 * n) + 0.5 + ((double)n * n)));
    }

    // A block holds 256 KiB: many rows, three rows or a single row that needs more.
    [Theory]
    [InlineData(3, BlockRowCount)]
    [InlineData(10_000, 3)]
    [InlineData(40_000, 1)]
    public void WideValues_AreCalculatedInBlocksOfFewRows(int elementCount, int expectedBlockRowCount)
    {
        const int rowCount = 7;
        var elements = Enumerable.Range(0, rowCount * elementCount).Select(value => (double)value).ToArray();
        var table = new DataFrame([new Series<double>("v", new NDArray<double>([rowCount, elementCount], elements))]);
        var compiled = (Square(Variable("v")) - Variable("v")).Build().Compile(table);

        compiled.TypedProgram!.BlockRowCount.ShouldBe(expectedBlockRowCount);
        compiled.Evaluate<double>(table).Data.AsSpan().ToArray().ShouldBe(elements.Select(value => (value * value) - value));
    }

    // A vector of one or several elements takes the typed path, and each element is calculated like a number in a row of its own.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, BlockRowCount + 3)]
    [InlineData(7, 300)]
    public void VectorsAndNumbers_GiveTheSameValuesInRandomFormulas(int elementCount, int rowCount)
    {
        string[] variables = ["a", "b", "c"];
        var random = RandomNumberGenerator.Create(7);
        var columns = variables.Select(_ => random.NextDoubles(rowCount * elementCount).Select(value => (4.0 * value) - 1.0).ToArray()).ToArray();
        var numbers = new DataFrame(variables.Zip(columns, (name, values) => new Series<double>(name, values)));
        var vectors = new DataFrame(
            variables.Zip(columns, (name, values) => new Series<double>(name, new NDArray<double>([rowCount, elementCount], values))));

        // A jump, or a periodic function of a huge number, turns a difference in the last digit into another value.
        FunctionSymbol[] sensitiveFunctions =
        [
            Symbols.Sine, Symbols.Cosine, Symbols.Tangent, Symbols.Atan2, Symbols.Sign, Symbols.FloorDivide, Symbols.Remainder, Symbols.FMod,
            Symbols.Floor, Symbols.Ceil, Symbols.Trunc, Symbols.Round
        ];
        var space = new ExpressionTreeSearchSpace(30, 9, [.. Symbols.NumericOperations.Except(sensitiveFunctions)], variables);
        var singleFunctions = Symbols.NumericOperations
            .Select(function => function.Call([.. variables.Take(function.Arity).Select(name => Variable(name))]).Build());
        var randomFormulas = Enumerable.Range(1, 200).Select(tree => ProbabilisticTreeCreator.Create(random, space, requestedLength: 1 + (tree % 30)));

        foreach (var expression in singleFunctions.Concat(randomFormulas))
        {
            var expected = expression.EvaluateNumbers(numbers);
            var compiled = expression.Compile(vectors);
            if (compiled.RequiredInputs.Columns.IsEmpty)
                continue;

            compiled.TypedProgram.ShouldNotBeNull();
            var actual = compiled.Evaluate<double>(vectors).Data.AsSpan().ToArray();
            for (var i = 0; i < expected.Length; i++)
            {
                // Infinities and missing values have no difference to compare.
                if (double.IsFinite(expected[i]))
                    actual[i].ShouldBe(expected[i], 1e-9 * Math.Max(1.0, Math.Abs(expected[i])), expression.ToInfixString());
                else
                    actual[i].ShouldBe(expected[i], expression.ToInfixString());
            }
        }
    }

    [Fact]
    public void ManyCallsAtOnce_DoNotDisturbEachOther()
    {
        var random = RandomNumberGenerator.Create(3);
        var table = new DataFrame(
        [
            new Series<double>("v", new NDArray<double>([5000, 9], random.NextDoubles(45_000))),
            new Series<int>("n", Enumerable.Range(0, 5000))
        ]);
        var compiled = InfixExpressionParser.Parse("mean(exp(v) - sum(v)) + n * n").Compile(table);
        var expected = compiled.Evaluate<double>(table).GetValues().ToArray();

        var results = new double[64][];
        Parallel.For(0, results.Length, i => results[i] = compiled.Evaluate<double>(table).GetValues().ToArray());

        results.ShouldAllBe(result => result.Zip(expected, (actual, value) => Math.Abs(actual - value) <= 1e-12 * Math.Abs(value)).All(isClose => isClose));
    }

    [Theory]
    [InlineData("n + n", "Add")]
    [InlineData("sum(counts)", "Sum")]
    [InlineData("toInt32(x)", "ToInt32")]
    [InlineData("toBoolean(x)", "ToBoolean")]
    public void AResultThatDoesNotFit_NamesTheOperationAndLeavesTheNextCallIntact(string formula, string operation)
    {
        var failing = CreateTable(int.MaxValue, double.NaN);
        var compiled = InfixExpressionParser.Parse(formula).Compile(failing);

        Should.Throw<OverflowException>(() => compiled.Evaluate(failing)).Message.ShouldContain(operation);
        compiled.Evaluate(CreateTable(1, 1.0)).Count.ShouldBe(BlockRowCount + 1);

        // Only the last row, which is in the second block, can fail.
        static DataFrame CreateTable(int lastInteger, double lastNumber)
        {
            var integers = new int[BlockRowCount + 1];
            integers[^1] = lastInteger;
            var numbers = new double[integers.Length];
            numbers[^1] = lastNumber;
            return new DataFrame(
            [
                new Series<int>("n", integers),
                new Series<double>("x", numbers),
                new Series<int>("counts", new NDArray<int>([integers.Length, 2], integers.SelectMany(value => new[] { value, 1 }).ToArray()))
            ]);
        }
    }

    [Fact]
    public void Evaluate_NeverConvertsTheResult()
    {
        var table = new DataFrame([new Series<int>("n", [1, 2]), Series.FromRows("v", [[1.0, 2.0], [3.0, 4.0]])]);
        var number = Variable("n").Build().Compile(table);
        var array = Variable("v").Build().Compile(table);

        Should.Throw<InvalidOperationException>(() => number.Evaluate<double>(table)).Message.ShouldContain("Int32, not Float64");
        Should.Throw<InvalidOperationException>(() => number.Evaluate(table, new double[2]));
        Should.Throw<InvalidOperationException>(() => number.Evaluate<char>(table)).Message.ShouldContain("Char");
        Should.Throw<InvalidOperationException>(() => array.Evaluate(table, new double[4])).Message.ShouldContain("[2]");
        Should.Throw<ArgumentException>(() => number.Evaluate(table, new int[1])).ParamName.ShouldBe("destination");
        Should.Throw<ArgumentException>(() => array.Evaluate(table, Tensor.CreateFromShape<double>([2, 3]).AsTensorSpan())).ParamName.ShouldBe("destination");
        Should.Throw<ArgumentException>(() => array.Evaluate(table, Tensor.CreateFromShape<double>([4]).AsTensorSpan())).ParamName.ShouldBe("destination");
        Should.Throw<NotSupportedException>(() => array.Evaluate(table, new double[4], new double[4]));
        Should.Throw<NotSupportedException>(() => ExpressionInterpreter.Interpret(number, table));
    }

    [Fact]
    public void ATableWithAnotherShape_IsRejectedWithTheColumn()
    {
        var compiled = Mean(Variable("v")).Build().Compile(new DataSchema([new("v", DType.Float64, [2])]));

        var error = Should.Throw<ArgumentException>(() => compiled.Evaluate(new DataFrame([Series.FromRows("v", [[1.0, 2.0, 3.0]])])));

        error.ParamName.ShouldBe("data");
        error.Message.ShouldContain("'v'");
    }

    [Fact]
    public void ADestinationWithGaps_KeepsTheElementsBetween()
    {
        var table = new DataFrame([Series.FromRows("v", [[1.0, 2.0], [3.0, 4.0]])]);
        var storage = Enumerable.Repeat(-1.0, 6).ToArray();
        var destination = new TensorSpan<double>(storage, [2, 3]).Slice(new NRange(0, 2), new NRange(0, 2));

        (Variable("v") * Constant(2.0)).Build().Evaluate(table, destination);

        storage.ShouldBe([2.0, 4.0, -1.0, 6.0, 8.0, -1.0]);
    }

    // The table uses the memory without a copy, so the destination can be the same memory.
    [Theory]
    [InlineData("x + toFloat64(toInt32(x))")]
    [InlineData("x + x")]
    [InlineData("x")]
    public void ADestinationThatOverlapsAColumn_GetsTheSameResult(string formula)
    {
        const int rowCount = (2 * BlockRowCount) + 1;
        var storage = Enumerable.Range(0, rowCount + 1).Select(value => (double)value).ToArray();
        var expression = InfixExpressionParser.Parse(formula);
        var table = new DataFrame([Series<double>.FromOwnedArray("x", storage).AsRows(rowCount)]);
        var expected = expression.EvaluateNumbers(table);

        expression.Evaluate(table, storage.AsSpan(1));

        storage[1..].ShouldBe(expected);
    }

    [Fact]
    public void ASearch_ScoresAResultThatDoesNotFitLikeAMissingOne()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0, 1e300])]), new Series<double>("y", [1.0, 2.0]));
        var space = new ExpressionTreeSearchSpace(5, 3, [Symbols.ToInt32, Symbols.Logarithm], ["x"]);
        var problem = new SymbolicRegressionProblem(data, space);

        double.IsNaN(problem.Evaluate(ToInt32(Variable("x")).Build())[0]).ShouldBeTrue();
        problem.Evaluate(Constant(2).Build())[0].ShouldBe(0.5); // ((2 - 1)² + 0) / 2
        Should.Throw<OverflowException>(() => ToInt32(Variable("x")).Build().ToRegressor().Predict(data.Inputs));
        Constant(2).Build().ToRegressor().Predict(data.Inputs).GetValues().ToArray().ShouldBe([2.0, 2.0]);
    }
}

file static class SeriesTestExtensions
{
    /// <summary>Returns a column with the first rows, which shares the memory.</summary>
    internal static Series<double> AsRows(this Series<double> series, int rowCount) => new(series.Name, series.Data[..rowCount]);
}
