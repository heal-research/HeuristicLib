using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Genotypes.SymbolicExpressions.Formatting;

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
    public void CSharpCode_ComputesTheSameValueAsTheExpression(string operation, double x)
    {
        const double y = 2.5;
        var symbol = Symbols.AllOperations.Single(symbol => symbol.Name == operation);
        var expression = Apply(symbol, symbol.Arity == 1 ? [Variable("x")] : [Variable("x"), Variable("y")]).Build();

        CompileAndRun(expression.ToCSharpString(), x, y)
            .ShouldBe(expression.EvaluateSingleRow(("x", x), ("y", y)), 1e-12);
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
        var expression = FixedConstant(value).Build();

        expression.ToCSharpString().ShouldBe(csharp);
        expression.ToPythonString().ShouldBe(python);
        expression.ToLatexString().ShouldBe(latex);
    }

    private static string Format(string operation, IExpressionFormatter formatter)
    {
        var symbol = Symbols.AllOperations.Single(symbol => symbol.Name == operation);

        return formatter.Format(Apply(symbol, symbol.Arity == 1 ? [Variable("x")] : [Variable("x"), Variable("y")]).Build());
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
