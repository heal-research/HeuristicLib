using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Checks that <see cref="Symbols.If"/> calculates only the selected branch of each row.</summary>
public sealed class ConditionalEvaluationTests
{
    private const int BlockRowCount = 4096;

    private static readonly ExpressionDraft X = Variable("x");
    private static readonly ExpressionDraft Zero = Constant(0.0);

    // Every row takes one of three branches. Each branch has a method that fails for a row of another one.
    [Fact]
    public void NestedConditions_CallEveryMethodOnlyForItsRows()
    {
        var otherwise = If(X < Zero, Only(row => row < 0).Call(X) + Constant(0.5), Constant(7.0));
        var formula = If(X > Zero, Only(row => row > 0).Call(X) * Constant(10.0), otherwise).Build().Compile();

        // The digits of the number to base 3 give the branches of eight rows.
        for (var pattern = 0; pattern < 6561; pattern++)
        {
            double[] x = [.. Enumerable.Range(0, 8).Select(row => (double)((pattern / (int)Math.Pow(3, row) % 3) - 1))];
            formula.Evaluate<double>(CreateTable(x)).GetValues().ToArray().ShouldBe(x.Select(value => value switch
            {
                > 0.0 => 10.0,
                < 0.0 => -0.5,
                _ => 7.0
            }));
        }
    }

    // A condition within a branch only sees the rows of this branch as well.
    [Fact]
    public void AConditionWithinABranch_IsCalculatedOnlyForItsRows()
    {
        var isLarge = Symbols.Function(
            "isLarge", x => x > 0.0 ? x > 1.0 : throw new InvalidOperationException("The row belongs to the other branch."));

        var formula = If(X > Zero, If(isLarge.Call(X), Constant(2.0), Constant(1.0)), Zero).Build();

        formula.EvaluateNumbers(CreateTable([-1.0, 1.0, 2.0, 0.0, 3.0])).ShouldBe([0.0, 1.0, 2.0, 0.0, 2.0]);
    }

    // rows: none; one; one block; one more; all rows in one branch, alternating or in runs across the border of a block
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(BlockRowCount, 1)]
    [InlineData(BlockRowCount + 1, 1)]
    [InlineData(BlockRowCount + 1, 3)]
    [InlineData((2 * BlockRowCount) + 5, 4000)]
    [InlineData(BlockRowCount + 1, int.MaxValue)]
    public void Results_DoNotDependOnTheGroupsOfRows(int rowCount, int runLength)
    {
        double[] x = [.. Enumerable.Range(0, rowCount).Select(row => row / runLength % 2 == 0 ? row + 1.0 : -row - 1.0)];
        var formula = If(X > Zero, (X * X) + X, Constant(3.0) - X).Build();

        formula.EvaluateNumbers(CreateTable(x)).ShouldBe(x.Select(value => value > 0.0 ? (value * value) + value : 3.0 - value));
        // The other branch in front, so that both take the first group of rows.
        If(X <= Zero, Constant(3.0) - X, (X * X) + X).Build().EvaluateNumbers(CreateTable(x))
            .ShouldBe(formula.EvaluateNumbers(CreateTable(x)));
    }

    [Fact]
    public void ABranchThatIsNotSelected_CannotFail()
    {
        var table = new DataFrame([new Series<int>("n", [0, 4, -5]), new Series<double>("x", [-1.0, double.NaN, Math.E])]);
        var (n, x) = (Variable("n"), Variable("x"));

        If(NotEqual(n, Constant(0)), ToInt32(Constant(10.0) / n), Constant(0)).Build().Evaluate<int>(table).GetValues().ToArray()
            .ShouldBe([0, 2, -2]);
        // The constant part overflows, but no row selects it.
        If(n > Constant(4), Constant(int.MaxValue) + Constant(1), n).Build().Evaluate<int>(table).GetValues().ToArray()
            .ShouldBe([0, 4, -5]);
        Should.Throw<OverflowException>(() => If(n >= Constant(4), Constant(int.MaxValue) + Constant(1), n).Build().Evaluate(table))
            .Message.ShouldBe("The operation Add has a result that does not fit into its type.");
        If(x > Zero, Log(x), Zero).Build().EvaluateNumbers(table).ShouldBe([0.0, 0.0, 1.0]);
        // Where calculates both, so the conversion of infinity fails for the first row.
        Should.Throw<OverflowException>(
            () => Where(NotEqual(n, Constant(0)), ToInt32(Constant(10.0) / n), Constant(0)).Build().Evaluate(table));
    }

    [Fact]
    public void AConstantCondition_CalculatesOneBranch()
    {
        var table = CreateTable([2.0, 3.0]);

        If(Constant(true), X, Only(_ => false).Call(X)).Build().EvaluateNumbers(table).ShouldBe([2.0, 3.0]);
        If(Constant(false), Only(_ => false).Call(X), X * X).Build().EvaluateNumbers(table).ShouldBe([4.0, 9.0]);
    }

    [Fact]
    public void Arrays_ComeWholeFromOneBranch()
    {
        var table = new DataFrame(
        [
            new Series<double>("v", new NDArray<double>([3, 2], [1.0, 2.0, 3.0, 4.0, 5.0, 6.0])),
            new Series<double>("x", [1.0, -1.0, 2.0]),
            new Series<bool>("b", new NDArray<bool>([3, 2], [true, false, false, false, true, true]))
        ]);
        var v = Variable("v");

        Evaluate(If(X > Zero, v * v, v)).ShouldBe([1.0, 4.0, 3.0, 4.0, 25.0, 36.0]);
        // The number expands to the shape of the other branch.
        Evaluate(If(X > Zero, v, X)).ShouldBe([1.0, 2.0, -1.0, -1.0, 5.0, 6.0]);
        Evaluate(If(X > Zero, Constant(9.0), v)).ShouldBe([9.0, 9.0, 3.0, 4.0, 9.0, 9.0]);
        Evaluate(If(X > Zero, v, Constant(1)) + v).ShouldBe([2.0, 4.0, 4.0, 5.0, 10.0, 12.0]);
        If(X > Zero, Sum(v), X).Build().EvaluateNumbers(table).ShouldBe([3.0, -1.0, 11.0]);
        If(X > Zero, Variable("b"), Constant(true)).Build().Evaluate<bool>(table).Data.AsSpan().ToArray()
            .ShouldBe([true, false, true, true, true, true]);
        If(X > Zero, Constant(1), Constant(2)).Build().Evaluate<int>(table).GetValues().ToArray().ShouldBe([1, 2, 1]);

        double[] Evaluate(ExpressionDraft formula) => formula.Build().Evaluate<double>(table).Data.AsSpan().ToArray();
    }

    // The value in the buffer below the selection must survive it, and the one above must not overwrite its result.
    [Fact]
    public void ASelection_LeavesTheOtherValuesAlone()
    {
        var formula = ((X + X) * If(X > Zero, If(X > Constant(1.0), X * X, X + X), Sqrt(Abs(X)))) - (X * X);

        formula.Build().EvaluateNumbers(CreateTable([1.0, 3.0, -4.0])).ShouldBe([3.0, 45.0, -32.0]);
    }

    [Theory]
    [InlineData("if(x, x, x)", "Symbol 'if' needs a Boolean condition, not Float64. Compare a number, or convert it with ToBoolean.")]
    [InlineData(
        "if(b, x, x)",
        "Symbol 'if' needs one Boolean value for each row, not Boolean[2]. Reduce it with Any or All, or select elements with Where.")]
    [InlineData(
        "if(greater(x, 0.0), b, x)",
        "Symbol 'if' cannot select from Boolean[2] and Float64. Convert the Boolean value with ToFloat64 or ToInt32 first.")]
    [InlineData("if(greater(x, 0.0), v, w)", "Symbol 'if' cannot combine Float64[2] and Float64[3].")]
    public void UnsuitableTypes_AreRejected(string formula, string message)
    {
        var schema = new DataSchema(
            [new ColumnSchema("x"), new ColumnSchema("b", DType.Boolean, [2]),
                new ColumnSchema("v", DType.Float64, [2]), new ColumnSchema("w", DType.Float64, [3])]);

        Should.Throw<InvalidOperationException>(() => InfixExpressionParser.Parse(formula).Compile(schema))
            .Message.ShouldStartWith(message);
    }

    [Fact]
    public void PlainNumbers_TakeOneBranchPerRow()
    {
        var formula = If(X > Zero, Only(row => row > 0).Call(X), Constant(-1.0)).Build().Compile();
        var results = new double[3];

        formula.Evaluate([2.0, -2.0, 5.0], results, observationCount: 3);

        results.ShouldBe([2.0, -1.0, 5.0]);
    }

    /// <summary>Returns the row unchanged, but fails for one that it must not see.</summary>
    private static ExternalFunctionSymbol Only(Predicate<double> isAllowed) =>
        Symbols.Function("only", x => isAllowed(x) ? x : throw new InvalidOperationException($"The method received {x}."));

    private static DataFrame CreateTable(double[] x) => new([new Series<double>("x", x)]);
}
