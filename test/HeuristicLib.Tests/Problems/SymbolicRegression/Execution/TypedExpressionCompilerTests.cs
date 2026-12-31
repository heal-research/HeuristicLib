using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Checks which types and shapes the compiler gives to a formula, and which it rejects.</summary>
public sealed class TypedExpressionCompilerTests
{
    private static readonly DataSchema Schema = new(
    [
        new("x"), new("n", DType.Int32), new("b", DType.Boolean), new("name", DType.String), new("long", DType.Int64),
        new("v2", DType.Float64, [2]), new("v3", DType.Float64, [3]), new("one", DType.Float64, [1]), new("none", DType.Float64, [0]),
        new("n3", DType.Int32, [3]), new("m23", DType.Float64, [2, 3]), new("m21", DType.Float64, [2, 1])
    ]);

    [Theory]
    [InlineData("x", "Float64")]
    [InlineData("n", "Int32")]
    [InlineData("b", "Boolean")]
    [InlineData("m23", "Float64[2, 3]")]
    // Operations with a form for integers, and the others.
    [InlineData("n + n", "Int32")]
    [InlineData("n - n", "Int32")]
    [InlineData("n * n", "Int32")]
    [InlineData("negate(n)", "Int32")]
    [InlineData("abs(n)", "Int32")]
    [InlineData("square(n)", "Int32")]
    [InlineData("cube(n)", "Int32")]
    [InlineData("n / n", "Float64")]
    [InlineData("pow(n, n)", "Float64")]
    [InlineData("sqrt(n)", "Float64")]
    [InlineData("n + x", "Float64")]
    [InlineData("n * fixed(int(2))", "Int32")]
    [InlineData("n * fixed(2)", "Float64")]
    [InlineData("n * param(k, int(2))", "Int32")]
    [InlineData("sign(n3)", "Int32[3]")]
    [InlineData("sign(x)", "Float64")]
    [InlineData("floorDivide(n, n)", "Int32")]
    [InlineData("remainder(n, x)", "Float64")]
    [InlineData("fMod(n3, n)", "Int32[3]")]
    [InlineData("minimum(n, n3)", "Int32[3]")]
    [InlineData("maximum(n, v3)", "Float64[3]")]
    [InlineData("clip(n, fixed(int(0)), n3)", "Int32[3]")]
    [InlineData("clip(n, fixed(0), n)", "Float64")]
    [InlineData("reciprocal(n)", "Float64")]
    [InlineData("exp2(n)", "Float64")]
    [InlineData("floor(n)", "Float64")]
    [InlineData("round(n)", "Float64")]
    [InlineData("atan2(v3, m21)", "Float64[2, 3]")]
    // Conversions keep the shape.
    [InlineData("toFloat64(b)", "Float64")]
    [InlineData("toInt32(v3)", "Int32[3]")]
    [InlineData("toBoolean(n)", "Boolean")]
    // Equal shapes, a number, a length of 1 and missing first dimensions.
    [InlineData("v3 + v3", "Float64[3]")]
    [InlineData("x + v3", "Float64[3]")]
    [InlineData("one + one", "Float64[1]")]
    [InlineData("one + x", "Float64[1]")]
    [InlineData("one + v3", "Float64[3]")]
    [InlineData("one + none", "Float64[0]")]
    [InlineData("v3 + m23", "Float64[2, 3]")]
    [InlineData("m21 + v3", "Float64[2, 3]")]
    [InlineData("n3 + n", "Int32[3]")]
    // Reductions.
    [InlineData("sum(n3)", "Int32")]
    [InlineData("sum(m23)", "Float64")]
    [InlineData("mean(n3)", "Float64")]
    [InlineData("mean(one)", "Float64")]
    [InlineData("prod(n3)", "Int32")]
    [InlineData("max(n3)", "Int32")]
    [InlineData("min(v3)", "Float64")]
    [InlineData("std(n3)", "Float64")]
    [InlineData("norm(n3)", "Float64")]
    [InlineData("argMin(v3)", "Int32")]
    [InlineData("argMax(m23)", "Int32")]
    [InlineData("dot(n3, n3)", "Int32")]
    [InlineData("dot(n3, v3)", "Float64")]
    [InlineData("any(less(v3, x))", "Boolean")]
    [InlineData("all(toBoolean(n3))", "Boolean")]
    // Boolean results and selections.
    [InlineData("equal(n, x)", "Boolean")]
    [InlineData("equal(b, b)", "Boolean")]
    [InlineData("greaterEqual(v3, m21)", "Boolean[2, 3]")]
    [InlineData("and(b, less(v3, x))", "Boolean[3]")]
    [InlineData("not(b)", "Boolean")]
    [InlineData("isNaN(v3)", "Boolean[3]")]
    [InlineData("isFinite(n)", "Boolean")]
    [InlineData("where(b, n, n)", "Int32")]
    [InlineData("where(b, n, x)", "Float64")]
    [InlineData("where(b, b, b)", "Boolean")]
    [InlineData("where(b, v3, n)", "Float64[3]")]
    [InlineData("where(less(m21, x), n3, n)", "Int32[2, 3]")]
    [InlineData("where(toBoolean(one), x, x)", "Float64[1]")]
    public void ResultType_FollowsFromTheTypesOfTheColumns(string formula, string expected)
    {
        var expression = InfixExpressionParser.Parse(formula);

        $"{expression.Compile(Schema).ResultType}".ShouldBe(expected);
        $"{expression.Compile(Schema, optimize: false).ResultType}".ShouldBe(expected);
    }

    [Theory]
    [InlineData("v3 + v2", "'+'", "Float64[3] and Float64[2]")]
    [InlineData("m23 * v2", "'*'", "Float64[2, 3] and Float64[2]")]
    [InlineData("none + v3", "'+'", "Float64[0] and Float64[3]")]
    [InlineData("b + x", "'+'", "Boolean and Float64")]
    [InlineData("n * b", "'*'", "Int32 and Boolean")]
    [InlineData("negate(b)", "'negate'", "Boolean")]
    [InlineData("sum(x)", "'sum'", "not Float64")]
    [InlineData("mean(none)", "'mean'", "not Float64[0]")]
    [InlineData("floorDivide(b, n)", "'floorDivide'", "Boolean and Int32")]
    [InlineData("clip(b, n, n)", "'maximum'", "Boolean and Int32")]
    [InlineData("minimum(v3, v2)", "'minimum'", "Float64[3] and Float64[2]")]
    [InlineData("less(b, x)", "'less'", "Boolean and Float64")]
    [InlineData("less(b, b)", "'less'", "Boolean and Boolean")]
    [InlineData("equal(b, n)", "'equal'", "Boolean and Int32")]
    [InlineData("isNaN(b)", "'isNaN'", "Boolean")]
    [InlineData("and(b, x)", "'and'", "not Boolean and Float64")]
    [InlineData("not(n)", "'not'", "not Int32")]
    [InlineData("max(x)", "'max'", "not Float64")]
    [InlineData("argMin(none)", "'argMin'", "not Float64[0]")]
    [InlineData("std(toBoolean(v3))", "'std'", "Boolean[3]")]
    [InlineData("any(v3)", "'any'", "not Float64[3]")]
    [InlineData("all(b)", "'all'", "not Boolean")]
    [InlineData("dot(v3, v2)", "'dot'", "not Float64[3] and Float64[2]")]
    [InlineData("dot(v3, one)", "'dot'", "not Float64[3] and Float64[1]")]
    [InlineData("dot(m23, m23)", "'dot'", "not Float64[2, 3] and Float64[2, 3]")]
    [InlineData("dot(x, x)", "'dot'", "not Float64 and Float64")]
    [InlineData("dot(none, none)", "'dot'", "not Float64[0]")]
    [InlineData("where(x, x, x)", "'where'", "not Float64")]
    [InlineData("where(b, b, x)", "'where'", "Boolean and Float64")]
    [InlineData("where(b, v3, v2)", "'where'", "Boolean and Float64[3] and Float64[2]")]
    public void Compile_NamesTheFunctionAndTheTypesThatDoNotFit(string formula, string symbol, string types)
    {
        var expression = InfixExpressionParser.Parse(formula);

        var message = Should.Throw<InvalidOperationException>(() => expression.Compile(Schema)).Message;

        message.ShouldContain(symbol);
        message.ShouldContain(types);
    }

    [Fact]
    public void Compile_NamesEveryUnsuitableColumnBeforeOtherErrors()
    {
        var expression = InfixExpressionParser.Parse("sum(name) + long * missing");

        var error = Should.Throw<ArgumentException>(() => expression.Compile(Schema));

        error.ParamName.ShouldBe("schema");
        error.Message.ShouldContain("Column 'name' has elements of type String");
        error.Message.ShouldContain("Column 'long' has elements of type Int64");
        error.Message.ShouldContain("Column 'missing' is missing");
    }

    [Fact]
    public void Inputs_AreTheColumnsReadAndThoseDeclared()
    {
        var compiled = (Variable("n") + Variable("v3")).Build().Compile(Schema);

        compiled.RequiredInputs.ShouldBe(new DataSchema([new("n", DType.Int32), new("v3", DType.Float64, [3])]));
        compiled.DeclaredInputs.ShouldBe(Schema);
        (Variable("b") + Variable("a")).Build().Compile().DeclaredInputs.ShouldBe(new DataSchema([new("b"), new("a")]));
    }

    [Fact]
    public void ATableAndItsSchema_GiveEqualExpressions()
    {
        var table = new DataFrame([new Series<int>("n", [1])]);
        var expression = (Variable("n") * Constant(3)).Build();

        expression.Compile(table).ShouldBe(expression.Compile(table.Schema));
        expression.Compile(table).ShouldNotBe(expression.Compile());
    }

    [Fact]
    public void NumbersOnly_CompileToEqualExpressionsWithAndWithoutTheirSchema()
    {
        var expression = (Variable("x") + Constant(1.0)).Build();
        var compiled = expression.Compile();
        var withSchema = expression.Compile(new DataSchema([new ColumnSchema("x")]));

        withSchema.ShouldBe(compiled);
        withSchema.GetHashCode().ShouldBe(compiled.GetHashCode());
        // Plain numbers follow the order of the declared columns, so another column makes a difference.
        expression.Compile(new DataSchema([new ColumnSchema("x"), new ColumnSchema("y")])).ShouldNotBe(compiled);
    }

    // x becomes an array in each addition. The memory of the previous sum is then free for the next one.
    [Fact]
    public void NestedAdditionsOfANumberAndAnArray_NeedTheMemoryOfTwoArrays()
    {
        var schema = new DataSchema([new ColumnSchema("x"), new ColumnSchema("v", DType.Float64, [64])]);
        var sum = Enumerable.Range(0, 50).Aggregate(Variable("v"), (value, _) => Variable("x") + value);

        sum.Build().Compile(schema).TypedProgram!.LengthPerRow.ShouldBe(new BufferLength(Doubles: 128, Integers: 0, Booleans: 0));
    }

    [Fact]
    public void ANumberBesideAnArrayWithOneElement_GetsItsShape()
    {
        var schema = new DataSchema([new ColumnSchema("x"), new ColumnSchema("v", DType.Float64, [1])]);

        var step = (Variable("x") + Variable("v")).Build().Compile(schema).TypedProgram!.Steps.ShouldHaveSingleItem();

        step.Operands.Select(operand => operand.Type).ShouldBe([step.Result.Type, step.Result.Type]);
    }

    // Integers that only take part in calculations with doubles become doubles while compiling.
    [Theory]
    [InlineData("fixed(int(2)) * x")]
    [InlineData("x / param(int(4)) + pow(x, fixed(int(2)))")]
    [InlineData("sqrt(fixed(int(9))) + x")]
    [InlineData("exp(fixed(int(3)) * fixed(int(2))) * x")]
    public void IntegerConstantsAmongDoubles_NeedNoTypedProgram(string formula)
    {
        InfixExpressionParser.Parse(formula).Compile().TypedProgram.ShouldBeNull();
    }

    // Without optimization, the converted constants must be the same as with it.
    [Theory]
    [InlineData("(x + n * n) / (n - sum(n3) * fixed(int(2)))")]
    [InlineData("n / (n + n) + sqrt(n * n)")]
    public void ConversionsInsertedBelowOtherValues_KeepTheOperandsTogether(string formula)
    {
        var table = new DataFrame([new Series<double>("x", [1.0]), new Series<int>("n", [3]), Series.FromRows("n3", [[1, 2, 4]])]);
        var expected = formula.StartsWith('(') ? 10.0 / (3.0 - 14.0) : (3.0 / 6.0) + 3.0;

        foreach (var optimize in new[] { true, false })
        {
            var compiled = InfixExpressionParser.Parse(formula).Compile(table, optimize);
            compiled.Evaluate<double>(table).GetValue(0).ShouldBe(expected, tolerance: 1e-15);
        }
    }

    [Fact]
    public void FailingConstants_FailOnlyWhenTheyAreEvaluated()
    {
        var compiled = (Constant(2000000000) * Constant(3)).Build().Compile();

        compiled.ResultType.ShouldBe(new ExpressionType(DType.Int32));
        Should.Throw<OverflowException>(() => compiled.Evaluate(new DataFrame(rowCount: 1))).Message.ShouldContain("Multiply");
    }

    [Fact]
    public void ConstantsOfEveryType_FoldToOneValue()
    {
        var compiled = ToFloat64(ToBoolean(ToInt32(Constant(2.9)) - Constant(2))).Build().Compile();

        compiled.Length.ShouldBe(1);
        compiled.ToInfixString().ShouldBe("0");
    }
}
