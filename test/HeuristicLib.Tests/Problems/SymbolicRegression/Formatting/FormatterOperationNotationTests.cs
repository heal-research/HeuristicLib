using System.Reflection;
using HEAL.HeuristicLib.Tests.TestSupport;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Formatting;

public sealed class FormatterOperationNotationTests
{
    // Compiles and runs the exported code, so a wrong function or swapped operands change the value. A negative x tells
    // the odd from the even operations; the operations with a real result only for positive values take a positive x.
    [Theory]
    [InlineData("+", 1.7)]
    [InlineData("-", 1.7)]
    [InlineData("*", 1.7)]
    [InlineData("/", 1.7)]
    [InlineData("negate", 1.7)]
    [InlineData("exp", 1.7)]
    [InlineData("log", 1.7)]
    [InlineData("sqrt", 1.7)]
    [InlineData("sin", 1.7)]
    [InlineData("cos", 1.7)]
    [InlineData("tan", 1.7)]
    [InlineData("tanh", 1.7)]
    [InlineData("abs", -1.7)]
    [InlineData("square", -1.7)]
    [InlineData("cube", -1.7)]
    [InlineData("cbrt", -1.7)]
    [InlineData("pow", 1.7)]
    [InlineData("root", 1.7)]
    [InlineData("aq", 1.7)]
    [InlineData("fMod", -7.2)]
    [InlineData("minimum", 1.7)]
    [InlineData("maximum", 1.7)]
    [InlineData("exp2", 1.7)]
    [InlineData("log2", 1.7)]
    [InlineData("log10", 1.7)]
    [InlineData("asin", 0.7)]
    [InlineData("acos", 0.7)]
    [InlineData("atan", 1.7)]
    [InlineData("atan2", 1.7)]
    [InlineData("hypot", 1.7)]
    [InlineData("degrees", 1.7)]
    [InlineData("radians", 1.7)]
    [InlineData("sinh", 1.7)]
    [InlineData("cosh", 1.7)]
    [InlineData("asinh", 1.7)]
    [InlineData("acosh", 1.7)]
    [InlineData("atanh", 0.7)]
    [InlineData("floor", -1.7)]
    [InlineData("ceil", -1.7)]
    [InlineData("trunc", -1.7)]
    [InlineData("round", -2.5)]
    public void CSharpCode_ComputesTheSameValueAsTheExpression(string operation, double x)
    {
        const double y = 2.5;
        var symbol = Symbols.NumericOperations.Single(symbol => symbol.Name == operation);
        var expression = Apply(symbol, symbol.Arity == 1 ? [Variable("x")] : [Variable("x"), Variable("y")]).Build();

        CompileAndRun(expression.ToCSharpString(), x, y)
            .ShouldBe(expression.EvaluateRow(("x", x), ("y", y)), 1e-12);
    }

    // The three points have x below, above and equal to y.
    [Theory]
    [InlineData("equal(x, y)")]
    [InlineData("notEqual(x, y)")]
    [InlineData("less(x, y)")]
    [InlineData("lessEqual(x, y)")]
    [InlineData("greater(x, y)")]
    [InlineData("greaterEqual(x, y)")]
    [InlineData("and(less(x, y), less(x, fixed(0)))")]
    [InlineData("or(less(x, y), less(x, fixed(5)))")]
    [InlineData("xor(less(x, y), less(x, fixed(5)))")]
    [InlineData("not(less(x, y))")]
    [InlineData("isFinite(x / (x - y))")]
    [InlineData("isNaN((x - y) / (x - y))")]
    [InlineData("isInfinity(x / (x - y))")]
    public void CSharpCode_SelectsTheSameValueAsTheExpression(string condition)
    {
        foreach (var selection in (string[])["where", "if"])
        {
            var expression = InfixExpressionParser.Parse($"{selection}({condition}, x + fixed(100), y)");
            foreach (var (x, y) in new[] { (1.0, 2.0), (4.0, 3.0), (2.0, 2.0) })
                CompileAndRun(expression.ToCSharpString(), x, y).ShouldBe(expression.EvaluateRow(("x", x), ("y", y)));
        }
    }

    // C# has no function with the same meaning for these.
    [Theory]
    [InlineData("floorDivide(x, y)")]
    [InlineData("reciprocal(x)")]
    [InlineData("expm1(x)")]
    [InlineData("argMax(x)")]
    [InlineData("dot(x, y)")]
    public void CSharpCode_WritesTheNameWithoutAFunctionOfTheSameMeaning(string formula)
    {
        InfixExpressionParser.Parse(formula).ToCSharpString().ShouldBe(formula);
    }

    // Expected functions as documented for Python's math module; abs and ** are part of the language.
    [Theory]
    [InlineData("-", "(x - y)")]
    [InlineData("*", "(x * y)")]
    [InlineData("/", "(x / y)")]
    [InlineData("negate", "(-x)")]
    [InlineData("exp", "math.exp(x)")]
    [InlineData("log", "math.log(x)")]
    [InlineData("sqrt", "math.sqrt(x)")]
    [InlineData("sin", "math.sin(x)")]
    [InlineData("cos", "math.cos(x)")]
    [InlineData("tan", "math.tan(x)")]
    [InlineData("tanh", "math.tanh(x)")]
    [InlineData("abs", "abs(x)")]
    [InlineData("square", "(x ** 2.0)")]
    [InlineData("cube", "(x ** 3.0)")]
    [InlineData("cbrt", "math.cbrt(x)")]
    [InlineData("root", "math.pow(x, 1.0 / y)")]
    [InlineData("reciprocal", "reciprocal(x)")]
    [InlineData("floorDivide", "(x // y)")]
    [InlineData("remainder", "(x % y)")]
    [InlineData("fMod", "math.fmod(x, y)")]
    [InlineData("minimum", "minimum(x, y)")]
    [InlineData("exp2", "math.exp2(x)")]
    [InlineData("expm1", "math.expm1(x)")]
    [InlineData("log2", "math.log2(x)")]
    [InlineData("log10", "math.log10(x)")]
    [InlineData("log1p", "math.log1p(x)")]
    [InlineData("asin", "math.asin(x)")]
    [InlineData("acos", "math.acos(x)")]
    [InlineData("atan", "math.atan(x)")]
    [InlineData("atan2", "math.atan2(x, y)")]
    [InlineData("hypot", "math.hypot(x, y)")]
    [InlineData("degrees", "math.degrees(x)")]
    [InlineData("radians", "math.radians(x)")]
    [InlineData("sinh", "math.sinh(x)")]
    [InlineData("cosh", "math.cosh(x)")]
    [InlineData("asinh", "math.asinh(x)")]
    [InlineData("acosh", "math.acosh(x)")]
    [InlineData("atanh", "math.atanh(x)")]
    [InlineData("floor", "math.floor(x)")]
    [InlineData("ceil", "math.ceil(x)")]
    [InlineData("trunc", "math.trunc(x)")]
    [InlineData("round", "round(x)")]
    [InlineData("equal", "(x == y)")]
    [InlineData("notEqual", "(x != y)")]
    [InlineData("less", "(x < y)")]
    [InlineData("lessEqual", "(x <= y)")]
    [InlineData("greater", "(x > y)")]
    [InlineData("greaterEqual", "(x >= y)")]
    [InlineData("and", "(x and y)")]
    [InlineData("or", "(x or y)")]
    [InlineData("xor", "(x != y)")]
    [InlineData("not", "(not x)")]
    [InlineData("isFinite", "math.isfinite(x)")]
    [InlineData("isNaN", "math.isnan(x)")]
    [InlineData("isInfinity", "math.isinf(x)")]
    [InlineData("where", "(y if x else z)")]
    [InlineData("if", "(y if x else z)")]
    public void PythonCode_NamesTheFunctionOfTheOperation(string operation, string expected)
    {
        Format(operation, ExpressionFormatters.Python).ShouldBe(expected);
    }

    [Theory]
    [InlineData("-", @"(\mathrm{x} - \mathrm{y})")]
    [InlineData("*", @"(\mathrm{x} \cdot \mathrm{y})")]
    [InlineData("/", @"\frac{\mathrm{x}}{\mathrm{y}}")]
    [InlineData("negate", @"-\mathrm{x}")]
    [InlineData("exp", @"\exp\left(\mathrm{x}\right)")]
    [InlineData("log", @"\log\left(\mathrm{x}\right)")]
    [InlineData("sqrt", @"\sqrt{\mathrm{x}}")]
    [InlineData("sin", @"\sin\left(\mathrm{x}\right)")]
    [InlineData("cos", @"\cos\left(\mathrm{x}\right)")]
    [InlineData("tan", @"\tan\left(\mathrm{x}\right)")]
    [InlineData("tanh", @"\tanh\left(\mathrm{x}\right)")]
    [InlineData("abs", @"\left|\mathrm{x}\right|")]
    [InlineData("cube", @"\left(\mathrm{x}\right)^3")]
    [InlineData("cbrt", @"\sqrt[3]{\mathrm{x}}")]
    [InlineData("pow", @"\left(\mathrm{x}\right)^{\mathrm{y}}")]
    [InlineData("aq", @"\frac{\mathrm{x}}{\sqrt{1 + \left(\mathrm{y}\right)^2}}")]
    [InlineData("reciprocal", @"\frac{1}{\mathrm{x}}")]
    [InlineData("exp2", @"2^{\mathrm{x}}")]
    [InlineData("log10", @"\log_{10}\left(\mathrm{x}\right)")]
    [InlineData("asin", @"\arcsin\left(\mathrm{x}\right)")]
    [InlineData("floor", @"\left\lfloor \mathrm{x} \right\rfloor")]
    [InlineData("maximum", @"\max\left(\mathrm{x}, \mathrm{y}\right)")]
    [InlineData("dot", @"(\mathrm{x} \cdot \mathrm{y})")]
    [InlineData("norm", @"\left\|\mathrm{x}\right\|")]
    [InlineData("lessEqual", @"(\mathrm{x} \le \mathrm{y})")]
    [InlineData("and", @"(\mathrm{x} \land \mathrm{y})")]
    [InlineData("not", @"\lnot \mathrm{x}")]
    [InlineData("expm1", @"\operatorname{expm1}\left(\mathrm{x}\right)")]
    public void Latex_WritesTheNotationOfTheOperation(string operation, string expected)
    {
        Format(operation, ExpressionFormatters.Latex).ShouldBe(expected);
    }

    // The languages name the special values differently, and the two infinities differ only in their sign.
    [Theory]
    [InlineData(double.NaN, "double.NaN", "math.nan", @"\mathrm{NaN}")]
    [InlineData(double.PositiveInfinity, "double.PositiveInfinity", "math.inf", @"\infty")]
    [InlineData(double.NegativeInfinity, "double.NegativeInfinity", "-math.inf", @"-\infty")]
    public void SpecialConstants_UseTheNotationOfTheLanguage(double value, string csharp, string python, string latex)
    {
        var expression = Constant(value).Build();

        expression.ToCSharpString().ShouldBe(csharp);
        expression.ToPythonString().ShouldBe(python);
        expression.ToLatexString().ShouldBe(latex);
    }

    private static string Format(string operation, IExpressionFormatter formatter)
    {
        var symbol = Symbols.BuiltInFunctions.Single(symbol => symbol.Name == operation);
        ExpressionDraft[] operands = [Variable("x"), Variable("y"), Variable("z")];

        return formatter.Format(Apply(symbol, operands[..symbol.Arity]).Build());
    }

    // The exported code exists only as text, so running it needs a compiled assembly and reflection to call it.
    private static double CompileAndRun(string code, double x, double y)
    {
        var source = $"using System; public static class Exported {{ public static double Run(double x, double y) => {code}; }}";
        var compilation = CSharpCompilation.Create("Exported",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var assembly = new MemoryStream();
        var result = compilation.Emit(assembly, cancellationToken: TestContext.Current.CancellationToken);
        result.Success.ShouldBeTrue(string.Join(Environment.NewLine, result.Diagnostics));

        return (double)Assembly.Load(assembly.ToArray()).GetType("Exported")!.GetMethod("Run")!.Invoke(null, [x, y])!;
    }
}
