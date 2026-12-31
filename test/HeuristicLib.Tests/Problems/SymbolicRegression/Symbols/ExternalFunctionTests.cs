using System.Numerics.Tensors;
using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Checks functions that a C# method calculates: their declaration, the choice of a version and their values.</summary>
public sealed class ExternalFunctionTests
{
    private const int BlockRowCount = 4096;

    private static readonly ArrayShapeRule.Dimension N = ArrayShapeRule.Variable("n");
    private static readonly ArrayShapeRule.Dimension M = ArrayShapeRule.Variable("m");
    private static readonly ExpressionDraft X = Variable("x");
    private static readonly ExpressionDraft Y = Variable("y");

    private delegate double Weighting(int count, double value);

    private static class Holder<T>
    {
        internal sealed record Inner(T Value);
    }

    [Fact]
    public void AMethodForNumbers_CalculatesEveryRow()
    {
        var factor = 3.0;
        var table = new DataFrame(
            [new Series<double>("x", [-2.0, 3.0]), new Series<double>("y", [5.0, 7.0]), new Series<int>("i", [2, 4])]);

        Evaluate<double>(Symbols.Function("square", x => x * x), X).ShouldBe([4.0, 9.0]);
        Evaluate<bool>(Symbols.Function("positive", x => x > 0), X).ShouldBe([false, true]);
        Evaluate<int>(Symbols.Function("sign", x => Math.Sign(x)), X).ShouldBe([-1, 1]);
        Evaluate<double>(Symbols.Function("product", (x, y) => x * y), X, Y).ShouldBe([-10.0, 21.0]);
        Evaluate<bool>(Symbols.Function("ordered", (x, y) => x < y), X, Y).ShouldBe([true, true]);
        Evaluate<double>(Symbols.Function("multiplyAdd", (x, y, z) => (x * y) + z), X, Y, X).ShouldBe([-12.0, 24.0]);
        Evaluate<double>(Symbols.Function("scale", (int i, double v) => i * v), Variable("i"), Y).ShouldBe([10.0, 28.0]);
        Evaluate<double>(Symbols.Function("abs", Math.Abs), X).ShouldBe([2.0, 3.0]);
        Evaluate<bool>(Symbols.Function("isNot", (bool x) => !x), X > Constant(0.0)).ShouldBe([true, false]);
        // Two methods of the same delegate type that differ only in a captured number.
        Evaluate<double>(CreateScale(factor), X).ShouldBe([-6.0, 9.0]);
        Evaluate<double>(CreateScale(factor + 1.0), X).ShouldBe([-8.0, 12.0]);
        Evaluate<double>(Symbols.Function("weighting", (Weighting)((count, value) => count + value)), Variable("i"), X)
            .ShouldBe([0.0, 7.0]);

        T[] Evaluate<T>(ExternalFunctionSymbol function, params ExpressionDraft[] inputs)
            where T : unmanaged
        {
            return function.Call(inputs).Build().Evaluate<T>(table).GetValues().ToArray();
        }

        static ExternalFunctionSymbol CreateScale(double factor) => Symbols.Function("scale", x => x * factor);
    }

    [Fact]
    public void AMethodForSpans_CalculatesEveryRow()
    {
        var table = CreateNumbers([0.0, 1.0, 2.0], [3.0, 4.0, 5.0]);

        Symbols.Function("exp", TensorPrimitives.Exp).Call(X).Build().EvaluateNumbers(table)
            .ShouldBe([1.0, Math.E, Math.E * Math.E], tolerance: 1e-14);
        Symbols.Function("add", TensorPrimitives.Add).Call(X, Y).Build().EvaluateNumbers(table).ShouldBe([3.0, 5.0, 7.0]);
        Symbols.Function("square", (x, result) => TensorPrimitives.Multiply(x, x, result)).Call(Y).Build().EvaluateNumbers(table)
            .ShouldBe([9.0, 16.0, 25.0]);
        // x + y + 10 * (x + y), from four inputs
        Symbols.Function("total", Total).Call(X, Y, X, Y).Build().EvaluateNumbers(table).ShouldBe([33.0, 55.0, 77.0]);
    }

    [Fact]
    public void AMethodForArrays_ReceivesTheRowsAsTheFirstDimension()
    {
        var table = new DataFrame(
        [
            new Series<double>("a", new NDArray<double>([2, 3], [1.0, 2.0, 3.0, 4.0, 5.0, 6.0])),
            new Series<double>("b", new NDArray<double>([2, 3], [1.0, 0.0, 1.0, 0.0, 2.0, 0.0])),
            new Series<int>("i", [10, 100])
        ]);
        var (a, b) = (Variable("a"), Variable("b"));

        CreateDot().Call(a, b).Build().EvaluateNumbers(table).ShouldBe([4.0, 10.0]);
        // The first inputs are values and not columns, so they come from the buffer.
        CreateDot().Call(a - b, b + b).Build().EvaluateNumbers(table).ShouldBe([4.0, 12.0]);

        var shift = Symbols.Function("shift", Shift, ArrayShapeRule.From([N], []).To([N]))
            .Call(a, Variable("i")).Build().Evaluate<double>(table);
        shift.ValueShape.ShouldBe([3]);
        shift.Data.AsSpan().ToArray().ShouldBe([11.0, 12.0, 13.0, 104.0, 105.0, 106.0]);

        // The columns of the outer product repeat b, multiplied by one element of a after the other.
        var outer = Symbols.Function("outer", Outer, ArrayShapeRule.From([N], [M]).To([N, M])).Call(a, b).Build().Evaluate<double>(table);
        outer.ValueShape.ShouldBe([3, 3]);
        outer.Data[..1].AsSpan().ToArray().ShouldBe([1.0, 0.0, 1.0, 2.0, 0.0, 2.0, 3.0, 0.0, 3.0]);
    }

    [Fact]
    public void AMethod_CanMakeAnArrayFromANumber()
    {
        var powers = Symbols.Function("powers", Powers, ArrayShapeRule.From([]).To([3]));
        var expression = Sum(powers.Call(X)).Build();

        expression.EvaluateNumbers(CreateNumbers([2.0, 10.0])).ShouldBe([7.0, 111.0]); // 1 + x + x²
        // The compiled form without a schema has no array column, but the method still makes one.
        expression.Compile().Evaluate<double>(CreateNumbers([2.0])).GetValue(0).ShouldBe(7.0);

        static void Powers(ReadOnlySpan<double> x, TensorSpan<double> result)
        {
            for (var row = 0; row < x.Length; row++)
            {
                for (var power = 0; power < 3; power++)
                    result[row, power] = Math.Pow(x[row], power);
            }
        }
    }

    // Each form of adapter: ready or compiled, for numbers, spans or arrays. The value in a row is 2 * x + 1.
    [Theory]
    [InlineData("ready number")]
    [InlineData("compiled number")]
    [InlineData("own delegate")]
    [InlineData("ready span")]
    [InlineData("compiled span")]
    [InlineData("array")]
    public void EveryAdapter_WorksForAnyNumberOfRowsAndThreads(string form)
    {
        var expression = CreateForm(form).Build().Compile();

        foreach (var rowCount in (int[])[0, 1, BlockRowCount, BlockRowCount + 1])
            CheckRows(rowCount);

        Parallel.For(0, 64, call => CheckRows(1000 + call));

        void CheckRows(int rowCount)
        {
            double[] x = [.. Enumerable.Range(0, rowCount).Select(row => (double)row)];
            expression.Evaluate<double>(CreateNumbers(x)).GetValues().ToArray().ShouldBe(x.Select(value => (2.0 * value) + 1.0));
        }

        static ExpressionDraft CreateForm(string form)
        {
            var one = Constant(1);
            return form switch
            {
                "ready number" => Symbols.Function("f", x => (2.0 * x) + 1.0).Call(X),
                "compiled number" => Symbols.Function("f", (int one, double x) => (2.0 * x) + one).Call(one, X),
                "own delegate" => Symbols.Function("f", (Weighting)((one, x) => (2.0 * x) + one)).Call(one, X),
                "ready span" => Symbols.Function("f", (x, result) =>
                {
                    TensorPrimitives.Multiply(x, 2.0, result);
                    TensorPrimitives.Add(result, 1.0, result);
                }).Call(X),
                "compiled span" => Symbols.Function("f", (ReadOnlySpan<int> one, ReadOnlySpan<double> x, Span<double> result) =>
                {
                    for (var i = 0; i < result.Length; i++)
                        result[i] = (2.0 * x[i]) + one[i];
                }).Call(one, X),
                _ => CreateDot().Call(
                    Symbols.Function("pair", (ReadOnlySpan<double> x, TensorSpan<double> result) =>
                    {
                        for (var row = 0; row < x.Length; row++)
                            (result[row, 0], result[row, 1]) = (x[row], 1.0);
                    }, ArrayShapeRule.From([]).To([2])).Call(X),
                    Symbols.Function("weights", (ReadOnlySpan<double> x, TensorSpan<double> result) =>
                    {
                        for (var row = 0; row < x.Length; row++)
                            (result[row, 0], result[row, 1]) = (2.0, 1.0);
                    }, ArrayShapeRule.From([]).To([2])).Call(X))
            };
        }
    }

    [Fact]
    public void AMethodForNumbers_ExpandsItsInputsLikeABuiltInFunction()
    {
        var table = new DataFrame(
        [
            new Series<double>("matrix", new NDArray<double>([1, 2, 3], [1.0, 2.0, 3.0, 4.0, 5.0, 6.0])),
            new Series<double>("row", new NDArray<double>([1, 3], [10.0, 20.0, 30.0])),
            new Series<double>("one", new NDArray<double>([1, 1], [100.0])),
            new Series<double>("pair", new NDArray<double>([1, 2], [0.0, 0.0]))
        ]);
        var plus = Symbols.Function("plus", (x, y) => x + y);

        Evaluate("matrix", "row").ShouldBe([11.0, 22.0, 33.0, 14.0, 25.0, 36.0]);
        Evaluate("one", "row").ShouldBe([110.0, 120.0, 130.0]);
        plus.Call(Constant(1.0), Variable("row")).Build().Evaluate<double>(table).Data.AsSpan().ToArray().ShouldBe([11.0, 21.0, 31.0]);
        Should.Throw<InvalidOperationException>(() => Evaluate("pair", "row"))
            .Message.ShouldStartWith("Symbol 'plus' cannot combine Float64[2] and Float64[3].");

        double[] Evaluate(string left, string right) =>
            plus.Call(Variable(left), Variable(right)).Build().Evaluate<double>(table).Data.AsSpan().ToArray();
    }

    // A shape rule never expands, not even a dimension of length 1.
    [Theory]
    [InlineData("three", "two")]
    [InlineData("three", "one")]
    [InlineData("three", "number")]
    [InlineData("matrix", "matrix")]
    public void AMethodForArrays_TakesOnlyShapesThatFitItsRule(string left, string right)
    {
        var schema = new DataSchema(
        [
            new ColumnSchema("number"), new ColumnSchema("one", DType.Float64, [1]), new ColumnSchema("two", DType.Float64, [2]),
            new ColumnSchema("three", DType.Float64, [3]), new ColumnSchema("matrix", DType.Float64, [3, 3])
        ]);

        Should.Throw<InvalidOperationException>(() => CreateDot().Call(Variable(left), Variable(right)).Build().Compile(schema))
            .Message.ShouldEndWith("because its shape rule is ([n], [n]) to [].");
        CreateDot().Call(Variable("three"), Variable("three")).Build().Compile(schema).ResultType.ShouldBe(new ExpressionType());
    }

    [Fact]
    public void AFixedLength_AcceptsOnlyThisLength()
    {
        var norm = Symbols.Function("norm", First, ArrayShapeRule.From([3]).To([]));

        norm.Call(Variable("v")).Build().Compile(CreateSchema(3)).ResultType.ShouldBe(new ExpressionType());
        Should.Throw<InvalidOperationException>(() => norm.Call(Variable("v")).Build().Compile(CreateSchema(2)))
            .Message.ShouldBe("Symbol 'norm' cannot calculate with Float64[2], because its shape rule is ([3]) to [].");

        static DataSchema CreateSchema(int length) => new([new ColumnSchema("v", DType.Float64, [length])]);
    }

    [Fact]
    public void AnArrayTooLargeForMemory_IsRejected()
    {
        var outer = Symbols.Function("outer", Outer, ArrayShapeRule.From([N], [M]).To([N, M]));
        var schema = new DataSchema([new ColumnSchema("v", DType.Float64, [50_000])]);

        Should.Throw<InvalidOperationException>(() => outer.Call(Variable("v"), Variable("v")).Build().Compile(schema));
    }

    [Fact]
    public void AnExactMatch_IsPreferredToAConversion()
    {
        var abs = Symbols.Function("abs", Math.Abs);
        var both = abs.Overload((int x) => Math.Abs(x));
        var table = new DataFrame([new Series<int>("i", [-2]), new Series<double>("x", [-2.5])]);

        both.Call(Variable("i")).Build().Evaluate<int>(table).GetValue(0).ShouldBe(2);
        both.Call(X).Build().Evaluate<double>(table).GetValue(0).ShouldBe(2.5);
        // Overload leaves the original as it was, which converts the integer.
        abs.Call(Variable("i")).Build().Evaluate<double>(table).GetValue(0).ShouldBe(2.0);
    }

    [Fact]
    public void WithoutExactMatch_OnlyOneVersionMayFit()
    {
        var function = Symbols.Function("f", (int i, double x) => i + x).Overload((double x, int i) => i - x);
        var schema = new DataSchema([new ColumnSchema("i", DType.Int32), new ColumnSchema("x"), new ColumnSchema("b", DType.Boolean)]);

        Compile("i", "x").ShouldBe(new ExpressionType());
        Should.Throw<InvalidOperationException>(() => Compile("i", "i")).Message.ShouldBe(
            "Symbol 'f' has several versions that Int32 and Int32 fits after a conversion: [Int32, Float64] and [Float64, Int32]. "
            + "Convert the inputs with ToFloat64.");
        // A Boolean value and a Float64 never convert by themselves.
        Should.Throw<InvalidOperationException>(() => Compile("b", "x")).Message.ShouldBe(
            "Symbol 'f' has no version for Boolean and Float64. It has [Int32, Float64] and [Float64, Int32]. "
            + "Only an Int32 becomes a Float64 by itself.");
        Should.Throw<InvalidOperationException>(() => Compile("x", "x"));

        ExpressionType Compile(string left, string right)
        {
            return function.Call(Variable(left), Variable(right)).Build().Compile(schema).ResultType;
        }
    }

    [Fact]
    public void AnUnsuitableMethod_IsRejectedWithItsName()
    {
        Reject(() => Symbols.Function("text", (string x) => x), "compute",
            "Function 'text': The method returns String, but a result must be double, int or bool.");
        Reject(() => Symbols.Function("decimal", x => (decimal)x), "compute", "Function 'decimal': The method returns Decimal,");
        Reject(() => Symbols.Function("long", (long x) => 1.0), "compute",
            "Function 'long': Input 1 is Int64, but a method that returns its result takes only double, int or bool.");
        Reject(() => Symbols.Function("mixed", First), "shape",
            "Function 'mixed': The method uses arrays and therefore needs a shape rule,");
        Reject(() => Symbols.Function("list", (List<double> x) => 1.0), "compute", "Function 'list': Input 1 is List<double>,");
        Reject(() => Symbols.Function("nested", (Holder<int>.Inner x) => 1.0), "compute", "Function 'nested': Input 1 is Inner<int>,");
        Reject(() => Symbols.Function("view", (double y, ReadOnlySpan<double> x) => y), "compute",
            "Function 'view': Input 2 is ReadOnlySpan<double>,");
        Reject(() => Symbols.Function("empty", () => 1.0), "compute", "Function 'empty': The method needs at least one input.");
        Reject(() => Symbols.Function("action", () => { }), "compute",
            "Function 'action': The method returns nothing, so its last parameter must be a Span or TensorSpan of double, "
            + "int or bool for the result.");
        Reject(() => Symbols.Function("reader", (ReadOnlySpan<double> _, ReadOnlySpan<double> _) => { }), "compute",
            "Function 'reader': The method returns nothing, so its last parameter must be a Span or TensorSpan of double, "
            + "int or bool for the result, not ReadOnlySpan<double>.");
        Reject(() => Symbols.Function("writer", (Span<double> _, Span<double> _) => { }), "compute",
            "Function 'writer': Input 1 is Span<double>, but a method for many rows takes only");
        Reject(() => Symbols.Function("number", (double _, Span<double> _) => { }), "compute",
            "Function 'number': Input 1 is double, but a method for many rows takes only");
        Reject(() => Symbols.Function("long", (ReadOnlySpan<long> _, Span<double> _) => { }), "compute",
            "Function 'long': Input 1 is ReadOnlySpan<Int64>,");
        Reject(() => Symbols.Function("reference", (in ReadOnlySpan<double> _, Span<double> _) => { }), "compute",
            "Function 'reference': Input 1 is ReadOnlySpan`1&,");
        Should.Throw<ArgumentException>(() => Symbols.Function(" ", x => x)).ParamName.ShouldBe("name");
        Should.Throw<ArgumentNullException>(() => Symbols.Function("nothing", (Delegate)null!)).ParamName.ShouldBe("compute");
    }

    [Fact]
    public void AnUnsuitableShapeRule_IsRejectedWithTheFunction()
    {
        var pair = ArrayShapeRule.From([N], [N]).To([]);

        Reject(() => Symbols.Function("dot", Dot), "shape",
            "Function 'dot': The method uses arrays and therefore needs a shape rule, such as ArrayShapeRule.From([n]).To([]).");
        Reject(() => Symbols.Function("total", Total, pair), "shape",
            "Function 'total': Only a method with a ReadOnlyTensorSpan or TensorSpan has a shape rule.");
        Reject(() => Symbols.Function("first", First, pair), "shape",
            "Function 'first': The shape rule ([n], [n]) to [] has another number of inputs than the method, which has 1.");
        Reject(() => Symbols.Function("dot", Dot, ArrayShapeRule.From([N], []).To([])), "shape",
            "Function 'dot': Input 2 is ReadOnlyTensorSpan<double>, which does not fit [] in the shape rule ([n], []) to [].");
        Reject(() => Symbols.Function("shift", Shift, ArrayShapeRule.From([N], [N]).To([N])), "shape",
            "Function 'shift': Input 2 is ReadOnlySpan<int>, which does not fit [n]");
        Reject(() => Symbols.Function("dot", Dot, ArrayShapeRule.From([N], [N]).To([N])), "shape",
            "Function 'dot': The result is Span<double>, which does not fit [n]");
        Reject(() => ArrayShapeRule.From([N]).To([M]), "output", "The result has the length 'm', which no input has.");
        Reject(() => ArrayShapeRule.Variable(" "), "name", "");
        Should.Throw<ArgumentOutOfRangeException>(() => ArrayShapeRule.From([-1])).ParamName.ShouldBe("length");
    }

    [Fact]
    public void AnUnsuitableDerivative_IsRejectedWithTheFunction()
    {
        Reject(() => Symbols.Function("positive", x => x > 0, derivative: _ => 0.0), "derivative",
            "Function 'positive': A result of type bool has no derivative.");
        Reject(() => Symbols.Function("sign", x => Math.Sign(x), derivative: _ => 0.0), "derivative",
            "Function 'sign': A result of type int has no derivative.");
        Reject(() => Symbols.Function("number", (int i) => 1.0, backward: Nothing), "backward",
            "Function 'number': Without an input of type double, there is no derivative.");
        Reject(() => Symbols.Function("scale", (int i, double v) => i * v, backward: Nothing), "backward",
            "Function 'scale': The derivative must return nothing and take ("
            + "ReadOnlySpan<int>, ReadOnlySpan<double>, ReadOnlySpan<double>, ReadOnlySpan<double>, Span<double>): "
            + "the inputs, the result, the derivative by the result and a destination for each input of type double.");
        Reject(() => Symbols.Function("shift", Shift, ArrayShapeRule.From([N], []).To([N]), Nothing), "backward",
            "Function 'shift': The derivative must return nothing and take ("
            + "ReadOnlyTensorSpan<double>, ReadOnlySpan<int>, ReadOnlyTensorSpan<double>, ReadOnlyTensorSpan<double>, TensorSpan<double>):");

        static void Nothing()
        {
            // Only the signature matters here.
        }
    }

    [Fact]
    public void AnUnsuitableFurtherVersion_IsRejectedWithTheFunction()
    {
        var abs = Symbols.Function("abs", Math.Abs);

        Reject(() => abs.Overload((double x) => x), "compute", "Function 'abs': Another version already has the input types [Float64].");
        Reject(() => abs.Overload((int x, int y) => x + y), "compute",
            "Function 'abs': The method has 2 inputs, but the other versions have 1.");
        Reject(() => abs.Overload((string x) => x), "compute", "Function 'abs': The method returns String,");
        Reject(() => abs.Overload(First), "shape", "Function 'abs': The method uses arrays");
    }

    [Fact]
    public void Functions_AreEqualIfTheirNamesMethodsAndRulesAre()
    {
        CreateDot().ShouldBe(CreateDot());
        CreateDot().GetHashCode().ShouldBe(CreateDot().GetHashCode());
        CreateDot().ShouldNotBe(Symbols.Function("other", Dot, ArrayShapeRule.From([N], [N]).To([])));
        CreateDot().ShouldNotBe(Symbols.Function("dot", Dot, ArrayShapeRule.From([3], [3]).To([])));
        Symbols.Function("f", Math.Sin).ShouldNotBe(Symbols.Function("f", Math.Cos));
        Symbols.Function("f", Math.Sin).ShouldNotBe(Symbols.Function("f", Math.Sin, derivative: Math.Cos));
        Symbols.Function("exp", Math.Exp).ShouldNotBe(Symbols.Exponential);

        var expression = CreateDot().Call(X, X).Build();
        var schema = new DataSchema([new ColumnSchema("x", DType.Float64, [2])]);
        expression.ShouldBe(CreateDot().Call(X, X).Build());
        expression.Compile(schema).ShouldBe(CreateDot().Call(X, X).Build().Compile(schema));
        Symbols.Function("f", Math.Sin).Call(X).Build().Compile().ShouldNotBe(Symbols.Function("f", Math.Cos).Call(X).Build().Compile());
    }

    [Fact]
    public void Text_NamesTheFunctionAndIsReadWithTheSearchSpace()
    {
        var product = Symbols.Function("product", (x, y) => x * y);
        var space = new ExpressionTreeSearchSpace(5, 3, [product, Symbols.Variable(["x", "y"])]);
        var expression = product.Call(X, Y).Build(space);

        expression.ToInfixString().ShouldBe("product(x, y)");
        expression.Compile().ToInfixString().ShouldBe("product(x, y)");
        InfixExpressionParser.Parse("product(x, y)", space).ShouldBe(expression);
        InfixExpressionParser.TryParse("product(x, y)", out _).ShouldBeFalse();
        ExpressionMetrics.Complexity.Evaluate(expression).ShouldBe(5.0); // 1 plus 2 for every variable
    }

    [Theory]
    [InlineData("two words", "`two words`(x)")]
    [InlineData("a`b", "`a``b`(x)")]
    [InlineData("param", "`param`(x)")]
    public void AnUnusualName_IsQuotedInEveryText(string name, string expected)
    {
        var expression = Symbols.Function(name, x => x).Call(X).Build();

        expression.ToInfixString().ShouldBe(expected);
        expression.Compile().ToInfixString().ShouldBe(expected);
    }

    [Fact]
    public void TheSameVersion_BelongsToTheCompiledExpressionOnce()
    {
        var plus = Symbols.Function("plus", (x, y) => x + y).Overload((int x, int y) => x + y);

        var compiled = plus.Call(plus.Call(X, X), ToFloat64(plus.Call(Constant(1), Constant(2)))).Build().Compile();

        compiled.Functions.Select(function => function.Output).ShouldBe([DType.Float64, DType.Int32]);
        compiled.EvaluateRow(("x", 5.0)).ShouldBe(13.0);
        // A method might not be repeatable, so the compiler never calls it.
        compiled.InstructionCount.ShouldBe(8);
    }

    [Fact]
    public void AMethod_NeverWritesIntoItsInputs()
    {
        // Doubles its input after it wrote the result, which shows whether both share memory.
        var twice = Symbols.Function("twice", (x, result) =>
        {
            result.Fill(0.0);
            TensorPrimitives.Add(x, x, result);
        });
        double[] x = [1.0, 2.0];

        twice.Call(twice.Call(X + X)).Build().EvaluateNumbers(CreateNumbers(x)).ShouldBe([8.0, 16.0]);
    }

    [Fact]
    public void AnException_LeavesTheEvaluationAndTheSearchUnchanged()
    {
        var failing = Symbols.Function("failing", x => x < 100.0 ? x : throw new TimeoutException("Row 100."));
        var expression = failing.Call(X).Build();
        double[] x = [.. Enumerable.Range(0, 101).Select(row => (double)row)];

        Should.Throw<TimeoutException>(() => expression.EvaluateNumbers(CreateNumbers(x))).Message.ShouldBe("Row 100.");
        Should.Throw<TimeoutException>(() => expression.Compile().Evaluate(x, new double[101], observationCount: 101));

        var data = new RegressionData(CreateNumbers(x), new Series<double>("target", x));
        var searchSpace = new ExpressionTreeSearchSpace(3, 3, [failing, Symbols.Variable(["x"]), Symbols.Parameter()]);
        var problem = new SymbolicRegressionProblem(data, Metrics.MSE, searchSpace);
        Should.Throw<TimeoutException>(() => problem.Evaluate(expression));
    }

    // One Euler step of the oscillator v' = -spring(x), x' = v, whose force comes from a method of the user.
    [Fact]
    public void AMethod_CalculatesOneStepOfASimulation()
    {
        var spring = Symbols.Function("spring", (x, stiffness) => stiffness * x);
        var schema = new DataSchema([new ColumnSchema("x"), new ColumnSchema("v")]);
        var acceleration = Negate(spring.Call(X, Constant(4.0))).Build().Compile(schema);
        double[] state = [1.0, 0.5];
        double[] derivative = [state[1], 0.0];

        acceleration.Evaluate(state, derivative.AsSpan(1), observationCount: 1);

        derivative.ShouldBe([0.5, -4.0]);
        state.Zip(derivative, (value, change) => value + (0.25 * change)).ShouldBe([1.125, -0.5]);
    }

    private static void Reject(Action declaration, string parameterName, string message)
    {
        var exception = Should.Throw<ArgumentException>(declaration);
        exception.ParamName.ShouldBe(parameterName);
        exception.Message.ShouldStartWith(message);
    }

    private static DataFrame CreateNumbers(double[] x, double[]? y = null) =>
        new([new Series<double>("x", x), new Series<double>("y", y ?? new double[x.Length])]);

    private static ExternalFunctionSymbol CreateDot() => Symbols.Function("dot", Dot, ArrayShapeRule.From([N], [N]).To([]));

    private static void Dot(ReadOnlyTensorSpan<double> x, ReadOnlyTensorSpan<double> y, Span<double> result)
    {
        for (var row = 0; row < result.Length; row++)
        {
            result[row] = 0.0;
            for (var i = 0; i < x.Lengths[1]; i++)
                result[row] += x[row, i] * y[row, i];
        }
    }

    private static void First(ReadOnlyTensorSpan<double> x, Span<double> result)
    {
        for (var row = 0; row < result.Length; row++)
            result[row] = x[row, 0];
    }

    private static void Shift(ReadOnlyTensorSpan<double> x, ReadOnlySpan<int> offset, TensorSpan<double> result)
    {
        for (var row = 0; row < offset.Length; row++)
        {
            for (var i = 0; i < x.Lengths[1]; i++)
                result[row, i] = x[row, i] + offset[row];
        }
    }

    private static void Outer(ReadOnlyTensorSpan<double> x, ReadOnlyTensorSpan<double> y, TensorSpan<double> result)
    {
        for (var row = 0; row < x.Lengths[0]; row++)
        {
            for (var i = 0; i < x.Lengths[1]; i++)
            {
                for (var j = 0; j < y.Lengths[1]; j++)
                    result[row, i, j] = x[row, i] * y[row, j];
            }
        }
    }

    private static void Total(
        ReadOnlySpan<double> a, ReadOnlySpan<double> b, ReadOnlySpan<double> c, ReadOnlySpan<double> d, Span<double> result)
    {
        for (var i = 0; i < result.Length; i++)
            result[i] = a[i] + b[i] + (10.0 * (c[i] + d[i]));
    }
}
