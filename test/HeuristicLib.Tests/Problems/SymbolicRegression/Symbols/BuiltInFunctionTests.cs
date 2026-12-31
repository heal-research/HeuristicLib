using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Checks the values of the built-in functions. The formatter, complexity and derivative tests list them as well.</summary>
public sealed class BuiltInFunctionTests
{
    private const double Infinity = double.PositiveInfinity;
    private const double NaN = double.NaN;
    private const double Ln2 = 0.6931471805599453;

    // The values of expm1 and log1p are from NumPy 2, the others follow from the definition of the function.
    public static TheoryData<string, double[], double[]> UnaryFunctions => new()
    {
        { "reciprocal", [4.0, -0.5, 0.0, -0.0, Infinity, NaN], [0.25, -2.0, Infinity, -Infinity, 0.0, NaN] },
        { "sign", [3.0, -0.1, 0.0, -0.0, Infinity, -Infinity, NaN], [1.0, -1.0, 0.0, 0.0, 1.0, -1.0, NaN] },
        { "exp2", [3.0, -1.0, 0.0, 1024.0, -Infinity, NaN], [8.0, 0.5, 1.0, Infinity, 0.0, NaN] },
        {
            "expm1",
            [0.0, -0.0, 1e-17, 1e-10, -1e-10, 1e-5, 0.5, -40.0, 710.0, Infinity, -Infinity, NaN],
            [0.0, -0.0, 1e-17, 1.00000000005e-10, -9.999999999500001e-11, 1.0000050000166668e-05, 0.6487212707001282, -1.0, Infinity, Infinity, -1.0, NaN]
        },
        { "log2", [8.0, 0.5, 0.0, -1.0, Infinity, NaN], [3.0, -1.0, -Infinity, NaN, Infinity, NaN] },
        { "log10", [1000.0, 0.1, 0.0, -1.0, Infinity, NaN], [3.0, -1.0, -Infinity, NaN, Infinity, NaN] },
        {
            "log1p",
            [0.0, -0.0, 1e-17, 1e-10, -1e-10, 1e-5, 0.5, -0.9999, 1e300, -1.0, -2.0, Infinity, NaN],
            [0.0, -0.0, 1e-17, 9.999999999500001e-11, -1.00000000005e-10, 9.99995000033333e-06, 0.4054651081081644, -9.210340371976294, 690.7755278982137, -Infinity, NaN, Infinity, NaN]
        },
        { "asin", [1.0, -0.5, 0.0, 2.0, NaN], [Math.PI / 2.0, -Math.PI / 6.0, 0.0, NaN, NaN] },
        { "acos", [1.0, 0.5, -1.0, 2.0, NaN], [0.0, Math.PI / 3.0, Math.PI, NaN, NaN] },
        { "atan", [1.0, 0.0, -0.0, Infinity, -Infinity, NaN], [Math.PI / 4.0, 0.0, -0.0, Math.PI / 2.0, -Math.PI / 2.0, NaN] },
        { "degrees", [Math.PI, 0.0, -Infinity, NaN], [180.0, 0.0, -Infinity, NaN] },
        { "radians", [180.0, -0.0, Infinity, NaN], [Math.PI, -0.0, Infinity, NaN] },
        { "sinh", [Ln2, -Ln2, 0.0, -Infinity, NaN], [0.75, -0.75, 0.0, -Infinity, NaN] },
        { "cosh", [Ln2, -Ln2, 0.0, -Infinity, NaN], [1.25, 1.25, 1.0, Infinity, NaN] },
        { "asinh", [0.75, -0.75, 0.0, Infinity, NaN], [Ln2, -Ln2, 0.0, Infinity, NaN] },
        { "acosh", [1.25, 1.0, 0.5, Infinity, NaN], [Ln2, 0.0, NaN, Infinity, NaN] },
        { "atanh", [0.6, -0.6, 0.0, 1.0, 2.0, NaN], [Ln2, -Ln2, 0.0, Infinity, NaN, NaN] },
        { "floor", [1.7, -1.2, -0.0, -Infinity, NaN], [1.0, -2.0, -0.0, -Infinity, NaN] },
        { "ceil", [1.2, -1.7, -0.2, Infinity, NaN], [2.0, -1.0, -0.0, Infinity, NaN] },
        { "trunc", [1.7, -1.7, -0.2, Infinity, NaN], [1.0, -1.0, -0.0, Infinity, NaN] },
        // From NumPy.
        { "round", [0.5, 1.5, 2.5, -0.5, -1.5, -2.5, 2.4999999999999996, 1e300, NaN], [0.0, 2.0, 2.0, -0.0, -2.0, -2.0, 2.0, 1e300, NaN] }
    };

    [Theory]
    [MemberData(nameof(UnaryFunctions))]
    public void AFunctionOfOneNumber_GivesItsValues(string name, double[] x, double[] expected)
    {
        ShouldBeTheSameNumbers(EvaluateRows(name, x), expected);
        ShouldBeTheSameNumbers(EvaluateArray(name, x), expected);
        ShouldBeTheSameNumbers([.. x.Select(value => Call(name, Constant(value)).Build().EvaluateRow())], expected);
    }

    // The values of the first six are from NumPy: floor_divide, remainder, fmod, arctan2, logaddexp and logaddexp2.
    public static TheoryData<string, double[], double[], double[]> BinaryFunctions => new()
    {
        { "floorDivide", Dividends, Divisors, [2.0, -3.0, -3.0, 2.0, 9.0, -10.0, 2.0, -3.0, 0.0, -0.0, -0.0, 2.0, -2.0, 3333333333333333.0, 0.0, -1.0, -1.0, Infinity, 2.0, 0.0, Infinity, NaN, -Infinity, NaN, 0.0, -1.0, NaN] },
        { "remainder", Dividends, Divisors, [1.0, 2.0, -2.0, -1.0, 0.09999999999999995, 5.551115123125783e-17, 1.5, 0.5, 0.0, 0.0, -0.0, 0.0, 0.0, 1.0, 1.0, 1e300, 1.0, 5.476641984772742e-11, 0.09999999999999998, 5e-324, NaN, NaN, NaN, NaN, 2.0, Infinity, NaN] },
        { "fMod", Dividends, Divisors, [1.0, -1.0, 1.0, -1.0, 0.09999999999999995, -0.09999999999999995, 1.5, -1.5, 0.0, -0.0, 0.0, 0.0, -0.0, 1.0, 1.0, -1.0, -1e-20, 5.476641984772742e-11, 0.09999999999999998, 5e-324, NaN, NaN, NaN, NaN, 2.0, -2.0, NaN] },
        {
            "atan2",
            [0.0, 0.0, -0.0, -0.0, 1.0, -1.0, 1.0, -1.0, 3.0, Infinity, Infinity, -Infinity, 1.0, 1.0, NaN],
            [0.0, -0.0, 0.0, -0.0, 0.0, 0.0, -1.0, -1.0, 4.0, Infinity, -Infinity, 1.0, Infinity, -Infinity, 1.0],
            [0.0, 3.141592653589793, -0.0, -3.141592653589793, 1.5707963267948966, -1.5707963267948966, 2.356194490192345, -2.356194490192345, 0.6435011087932844, 0.7853981633974483, 2.356194490192345, -1.5707963267948966, 0.0, 3.141592653589793, NaN]
        },
        {
            "logAddExp",
            [0.0, 1.0, 1000.0, -1000.0, Infinity, -Infinity, -Infinity, Infinity, 1.0, 0.0, NaN],
            [0.0, 2.0, 1000.0, -1001.0, Infinity, -Infinity, 1.0, -Infinity, -60.0, -36.0, 1.0],
            [0.6931471805599453, 2.313261687518223, 1000.6931471805599, -999.6867383124818, Infinity, -Infinity, 1.0, Infinity, 1.0, 2.319522830243569e-16, NaN]
        },
        {
            "logAddExp2",
            [0.0, 1.0, 1000.0, -1000.0, Infinity, -Infinity, -Infinity, Infinity, 1.0, 0.0, NaN],
            [0.0, 2.0, 1000.0, -1001.0, Infinity, -Infinity, 1.0, -Infinity, -60.0, -36.0, 1.0],
            [1.0, 2.584962500721156, 1001.0, -999.4150374992788, Infinity, -Infinity, 1.0, Infinity, 1.0, 2.0993975935248694e-11, NaN]
        },
        { "minimum", [1.0, 2.0, 0.0, -0.0, -Infinity, NaN, 1.0], [2.0, 1.0, -0.0, 0.0, 1.0, 1.0, NaN], [1.0, 1.0, -0.0, -0.0, -Infinity, NaN, NaN] },
        { "maximum", [1.0, 2.0, 0.0, -0.0, -Infinity, NaN, 1.0], [2.0, 1.0, -0.0, 0.0, 1.0, 1.0, NaN], [2.0, 2.0, 0.0, 0.0, 1.0, NaN, NaN] },
        { "hypot", [3.0, -5.0, 0.0, 3e200, Infinity], [4.0, 12.0, -0.0, 4e200, 1.0], [5.0, 13.0, 0.0, 5e200, Infinity] }
    };

    private static double[] Dividends => [7.0, -7.0, 7.0, -7.0, 1.0, -1.0, 5.5, -5.5, 0.0, -0.0, 0.0, 6.0, -6.0, 1e16, 1.0, -1.0, -1e-20, 1e300, 0.3, 5e-324, 1.0, 0.0, -1.0, Infinity, 2.0, -2.0, NaN];

    private static double[] Divisors => [3.0, 3.0, -3.0, -3.0, 0.1, 0.1, 2.0, 2.0, 3.0, 3.0, -3.0, 3.0, 3.0, 3.0, 1e300, 1e300, 1.0, 1e-10, 0.1, 2.0, 0.0, 0.0, 0.0, 2.0, Infinity, Infinity, 2.0];

    [Theory]
    [MemberData(nameof(BinaryFunctions))]
    public void AFunctionOfTwoNumbers_GivesItsValuesForColumnsArraysAndConstants(string name, double[] x, double[] y, double[] expected)
    {
        ShouldBeTheSameNumbers(EvaluateRows(name, x, y), expected);
        ShouldBeTheSameNumbers(EvaluateArray(name, x, y), expected);

        // The negations keep the other operand in the memory for intermediate results.
        var table = CreateRows([x, y]);
        ShouldBeTheSameNumbers([.. x.Select((value, i) => Call(name, Constant(value), Negate(Negate(Variable("x1")))).Build().EvaluateNumbers(table)[i])], expected);
        ShouldBeTheSameNumbers([.. y.Select((value, i) => Call(name, Negate(Negate(Variable("x0"))), Constant(value)).Build().EvaluateNumbers(table)[i])], expected);
        ShouldBeTheSameNumbers([.. x.Zip(y, (left, right) => Call(name, Constant(left), Constant(right)).Build().EvaluateRow())], expected);

        // One row without a table, as in a step of a simulation.
        var compiled = Call(name, Variable("x0"), Variable("x1")).Build().Compile(table.Schema);
        for (var i = 0; i < x.Length; i++)
        {
            var result = new double[1];
            compiled.Evaluate([x[i], y[i]], result, observationCount: 1);
            ShouldBeTheSameNumbers(result, [expected[i]]);
        }
    }

    [Fact]
    public void Clip_LimitsANumberToARange()
    {
        double[] x = [-5.0, 0.5, 5.0, Infinity, -Infinity, NaN];

        ShouldBeTheSameNumbers(Clip(Variable("x0"), Constant(-1.0), Constant(2.0)).Build().EvaluateNumbers(CreateRows([x])), [-1.0, 0.5, 2.0, 2.0, -1.0, NaN]);
    }

    // The function gives the same as with doubles, except that zero has no sign.
    [Theory]
    [InlineData("sign(a)", new[] { 1, -1, 1, -1, 1, -1, 0 })]
    [InlineData("floorDivide(a, b)", new[] { 2, -3, -3, 2, 2, -2, 0 })]
    [InlineData("remainder(a, b)", new[] { 1, 2, -2, -1, 0, 0, 0 })]
    [InlineData("fMod(a, b)", new[] { 1, -1, 1, -1, 0, 0, 0 })]
    [InlineData("minimum(a, b)", new[] { 3, -7, -3, -7, 3, -6, -3 })]
    [InlineData("maximum(a, b)", new[] { 7, 3, 7, -3, 6, 3, 0 })]
    [InlineData("clip(a, fixed(int(-2)), fixed(int(4)))", new[] { 4, -2, 4, -2, 4, -2, 0 })]
    public void IntegersStayIntegers(string formula, int[] expected)
    {
        var table = new DataFrame([new Series<int>("a", [7, -7, 7, -7, 6, -6, 0]), new Series<int>("b", [3, 3, -3, -3, 3, 3, -3])]);

        InfixExpressionParser.Parse(formula).Evaluate<int>(table).GetValues().ToArray().ShouldBe(expected);
    }

    [Theory]
    [InlineData("floorDivide(n, zero)", "FloorDivide")]
    [InlineData("remainder(n, zero)", "Remainder")]
    [InlineData("fMod(n, zero)", "FMod")]
    [InlineData("floorDivide(smallest, fixed(int(-1)))", "FloorDivide")]
    [InlineData("prod(large)", "Prod")]
    [InlineData("dot(large, large)", "Dot")]
    public void AnIntegerWithoutAResult_FailsLikeAnOverflow(string formula, string operation)
    {
        var table = new DataFrame(
        [
            new Series<int>("n", [7]), new Series<int>("zero", [0]), new Series<int>("smallest", [int.MinValue]), Series.FromRows("large", [[65536, 65536]])
        ]);

        Should.Throw<OverflowException>(() => InfixExpressionParser.Parse(formula).Evaluate<int>(table)).Message.ShouldContain(operation);
    }

    // The first row has the usual values, the second one equal extremes, the third one signed zeros and the last one NaN.
    [Theory]
    [InlineData("sum(v)", new[] { 14.0, 6.0, 0.0, NaN })]
    [InlineData("mean(v)", new[] { 3.5, 1.5, 0.0, NaN })]
    [InlineData("prod(v)", new[] { 0.0, 4.0, 0.0, NaN })]
    [InlineData("min(v)", new[] { 0.0, 1.0, -0.0, NaN })]
    [InlineData("max(v)", new[] { 8.0, 2.0, 0.0, NaN })]
    [InlineData("var(v)", new[] { 8.75, 0.25, 0.0, NaN })]
    [InlineData("std(v)", new[] { 2.958039891549808, 0.5, 0.0, NaN })]
    [InlineData("norm(v)", new[] { 9.16515138991168, 3.1622776601683795, 0.0, NaN })]
    [InlineData("dot(v, w)", new[] { 22.0, 9.0, 0.0, NaN })]
    [InlineData("toFloat64(argMin(v))", new[] { 2.0, 1.0, 0.0, 1.0 })]
    [InlineData("toFloat64(argMax(v))", new[] { 3.0, 0.0, 0.0, 1.0 })]
    public void AReduction_CoversTheElementsOfOneRow(string formula, double[] expected)
    {
        double[] v = [2.0, 4.0, 0.0, 8.0, 2.0, 1.0, 1.0, 2.0, 0.0, -0.0, 0.0, -0.0, Infinity, NaN, 1.0, NaN];
        double[] w = [1.0, 1.0, 2.0, 2.0, 1.0, 1.0, 2.0, 2.0, 1.0, 1.0, 2.0, 2.0, 1.0, 1.0, 2.0, 2.0];
        var expression = InfixExpressionParser.Parse(formula);

        ShouldBeTheSameNumbers(expression.EvaluateNumbers(CreateTable(4)), expected);
        ShouldBeTheSameNumbers(expression.EvaluateNumbers(CreateTable(1)), expected[..1]);
        expression.EvaluateNumbers(CreateTable(0)).ShouldBeEmpty();

        DataFrame CreateTable(int rowCount) => new(
        [
            new Series<double>("v", new NDArray<double>([rowCount, 4], v[..(4 * rowCount)])), new Series<double>("w", new NDArray<double>([rowCount, 4], w[..(4 * rowCount)]))
        ]);
    }

    [Theory]
    [InlineData("prod(counts)", 24)]
    [InlineData("min(counts)", -4)]
    [InlineData("max(counts)", 3)]
    [InlineData("dot(counts, counts)", 30)]
    // The elements count row by row: the smallest one is in the second row and the first column.
    [InlineData("argMin(matrix)", 2)]
    [InlineData("argMax(matrix)", 1)]
    // The product leaves the range of int and returns to zero.
    [InlineData("prod(counts * fixed(int(100000)) * toInt32(counts - counts))", 0)]
    public void AReductionOfIntegers_IsAnInteger(string formula, int expected)
    {
        var table = new DataFrame(
        [
            Series.FromRows("counts", [[3, 1, -4, -2]]), new Series<double>("matrix", new NDArray<double>([1, 2, 2], [5.0, 9.0, -1.0, 0.0]))
        ]);

        InfixExpressionParser.Parse(formula).Evaluate<int>(table).GetValue(0).ShouldBe(expected);
    }

    [Theory]
    [InlineData("equal", new[] { false, true, false, true, false })]
    [InlineData("notEqual", new[] { true, false, true, false, true })]
    [InlineData("less", new[] { true, false, false, false, false })]
    [InlineData("lessEqual", new[] { true, true, false, true, false })]
    [InlineData("greater", new[] { false, false, true, false, false })]
    [InlineData("greaterEqual", new[] { false, true, true, true, false })]
    public void AComparison_FollowsTheOrderOfNumbers(string name, bool[] expected)
    {
        // The last pair contains NaN, and -0 equals 0.
        var numbers = CreateRows([[1.0, 2.0, 3.0, -0.0, NaN], [2.0, 2.0, 2.0, 0.0, NaN]]);
        EvaluateBooleans($"{name}(x0, x1)", numbers).ShouldBe(expected);

        // The integers of the first row would be equal as numbers of type float.
        var integers = new DataFrame(
        [
            new Series<int>("x0", [int.MaxValue - 1, 2, 3]), new Series<int>("x1", [int.MaxValue, 2, 2]), new Series<double>("y", [int.MaxValue, 2.0, 2.0])
        ]);
        EvaluateBooleans($"{name}(x0, x1)", integers).ShouldBe(expected[..3]);
        EvaluateBooleans($"{name}(x0, y)", integers).ShouldBe(expected[..3]);
    }

    [Theory]
    [InlineData("equal(a, b)", new[] { true, false, false, true })]
    [InlineData("notEqual(a, b)", new[] { false, true, true, false })]
    [InlineData("and(a, b)", new[] { false, false, false, true })]
    [InlineData("or(a, b)", new[] { false, true, true, true })]
    [InlineData("xor(a, b)", new[] { false, true, true, false })]
    [InlineData("not(a)", new[] { true, true, false, false })]
    [InlineData("and(a, fixed(true))", new[] { false, false, true, true })]
    public void Logic_FollowsItsTruthTable(string formula, bool[] expected)
    {
        var table = new DataFrame([new Series<bool>("a", [false, false, true, true]), new Series<bool>("b", [false, true, false, true])]);

        EvaluateBooleans(formula, table).ShouldBe(expected);
    }

    [Theory]
    [InlineData("isFinite(x0)", new[] { true, false, false, false })]
    [InlineData("isNaN(x0)", new[] { false, true, false, false })]
    [InlineData("isInfinity(x0)", new[] { false, false, true, true })]
    public void ATestOfANumber_RecognizesNaNAndInfinity(string formula, bool[] expected)
    {
        EvaluateBooleans(formula, CreateRows([[1.0, NaN, Infinity, -Infinity]])).ShouldBe(expected);
    }

    [Fact]
    public void AnyAndAll_ReduceBooleanValues()
    {
        var table = new DataFrame([Series.FromRows("flags", [[true, true], [true, false], [false, false]])]);

        EvaluateBooleans("any(flags)", table).ShouldBe([true, true, false]);
        EvaluateBooleans("all(flags)", table).ShouldBe([true, false, false]);
    }

    [Fact]
    public void Where_SelectsValuesOfEveryType()
    {
        var table = new DataFrame(
        [
            new Series<bool>("b", [true, false]), new Series<double>("x", [0.5, NaN]), new Series<int>("n", [1, 2]), new Series<int>("m", [3, 4])
        ]);

        InfixExpressionParser.Parse("where(b, x, fixed(7))").EvaluateNumbers(table).ShouldBe([0.5, 7.0]);
        InfixExpressionParser.Parse("where(b, n, m)").Evaluate<int>(table).GetValues().ToArray().ShouldBe([1, 4]);
        InfixExpressionParser.Parse("where(b, x, n)").EvaluateNumbers(table).ShouldBe([0.5, 2.0]);
        EvaluateBooleans("where(b, b, not(b))", table).ShouldBe([true, true]);
    }

    [Fact]
    public void Where_CombinesTheShapesOfItsThreeInputs()
    {
        var table = new DataFrame(
        [
            new Series<bool>("condition", new NDArray<bool>([2, 2, 1], [true, false, false, true])),
            new Series<double>("row", new NDArray<double>([2, 1, 3], [1.0, 2.0, 3.0, 4.0, 5.0, 6.0])),
            new Series<double>("number", [-1.0, -2.0])
        ]);

        var result = Where(Variable("condition"), Variable("row"), Variable("number")).Build().Evaluate<double>(table);

        result.ValueShape.ShouldBe([2, 3]);
        result.Data.AsSpan().ToArray().ShouldBe([1.0, 2.0, 3.0, -1.0, -1.0, -1.0, -2.0, -2.0, -2.0, 4.0, 5.0, 6.0]);
    }

    [Fact]
    public void DraftOperators_StandForComparisonsAndLogic()
    {
        var (x, y) = (Variable("x"), Variable("y"));

        (x < y).Build().ToInfixString().ShouldBe("less(x, y)");
        (x <= y).Build().ToInfixString().ShouldBe("lessEqual(x, y)");
        (x > y).Build().ToInfixString().ShouldBe("greater(x, y)");
        (x >= y).Build().ToInfixString().ShouldBe("greaterEqual(x, y)");
        (x & y).Build().ToInfixString().ShouldBe("and(x, y)");
        (x | y).Build().ToInfixString().ShouldBe("or(x, y)");
        (x ^ y).Build().ToInfixString().ShouldBe("xor(x, y)");
        (!x).Build().ToInfixString().ShouldBe("not(x)");

        // These compare the drafts and do not build a formula.
        (x == Variable("x")).ShouldBeTrue();
        (x != y).ShouldBeTrue();
        Equal(x, y).Build().ToInfixString().ShouldBe("equal(x, y)");
    }

    [Fact]
    public void Groups_ContainTheirFunctionsInOrder()
    {
        Symbols.NumericOperations.Take(Symbols.ExtendedOperations.Count()).ShouldBe(Symbols.ExtendedOperations);
        Symbols.NumericOperations.Skip(Symbols.ExtendedOperations.Count()).Select(symbol => symbol.Name).ShouldBe(
        [
            "reciprocal", "sign", "floorDivide", "remainder", "fMod",
            "minimum", "maximum", "clip",
            "exp2", "expm1", "log2", "log10", "log1p", "logAddExp", "logAddExp2",
            "asin", "acos", "atan", "atan2", "hypot", "degrees", "radians",
            "sinh", "cosh", "asinh", "acosh", "atanh",
            "floor", "ceil", "trunc", "round"
        ]);
        Symbols.ComparisonOperations.Select(symbol => symbol.Name).ShouldBe(["equal", "notEqual", "less", "lessEqual", "greater", "greaterEqual"]);
        Symbols.LogicalOperations.Select(symbol => symbol.Name).ShouldBe(["and", "or", "xor", "not"]);
    }

    private static ExpressionDraft Call(string name, params ExpressionDraft[] inputs)
    {
        return Symbols.NumericOperations.Single(symbol => symbol.Name == name).Call(inputs);
    }

    private static double[] EvaluateRows(string name, params double[][] operands)
    {
        return Call(name, [.. operands.Select((_, i) => Variable($"x{i}"))]).Build().EvaluateNumbers(CreateRows(operands));
    }

    private static double[] EvaluateArray(string name, params double[][] operands)
    {
        var table = new DataFrame(operands.Select((values, i) => new Series<double>($"x{i}", new NDArray<double>([1, values.Length], values))));
        return Call(name, [.. operands.Select((_, i) => Variable($"x{i}"))]).Build().Evaluate<double>(table).Data.AsSpan().ToArray();
    }

    private static DataFrame CreateRows(double[][] operands) => new(operands.Select((values, i) => new Series<double>($"x{i}", values)));

    private static bool[] EvaluateBooleans(string formula, DataFrame table) => InfixExpressionParser.Parse(formula).Evaluate<bool>(table).GetValues().ToArray();

    // The functions round, so their last digits may differ from the expected ones. The sign of zero must be the same.
    private static void ShouldBeTheSameNumbers(double[] actual, double[] expected)
    {
        actual.Length.ShouldBe(expected.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            if (BitConverter.DoubleToInt64Bits(actual[i]) != BitConverter.DoubleToInt64Bits(expected[i]) && !double.IsNaN(actual[i]))
                Math.Abs(actual[i] / expected[i] - 1.0).ShouldBeLessThan(1e-14, $"position {i}: {actual[i]} instead of {expected[i]}");
            double.IsNaN(actual[i]).ShouldBe(double.IsNaN(expected[i]), $"position {i}: {actual[i]} instead of {expected[i]}");
        }
    }
}
