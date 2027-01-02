using HEAL.HeuristicLib.Tests.SymbolicRegression.Categories;
using HEAL.HeuristicLib.Tests.TestSupport;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Formatting;

public sealed class CodeFormatterSemanticsTests
{
    public static TheoryData<string> ConstantExpressions =>
    [
        // Integer literals would divide without a remainder, overflow, or fail to compile.
        "1 / 2",
        "100000 * 100000",
        // An integer literal has no negative zero.
        "x / -0",
        // Two adjacent minus signs would form the decrement operator.
        "negate(-2)",
        "negate(-0.5)",
        // Exponent notation is a floating-point literal already.
        "x + 1e20"
    ];

    [Theory]
    [MemberData(nameof(ConstantExpressions))]
    public void CSharp_EvaluatesLikeTheExpression(string infix)
    {
        var expression = InfixExpressionParser.Parse(infix);

        EvaluateCSharp(expression.ToCSharpString(), x: 3.0).ShouldBe(expression.EvaluateRow(("x", 3.0)));
    }

    // Python integers are exact and have no negative zero, so integer literals would not follow floating-point arithmetic.
    [Theory]
    [InlineData("x / -0", "(x / -0.0)")]
    [InlineData("9007199254740992 + 1", "(9007199254740992.0 + 1.0)")]
    [InlineData("x + 1e20", "(x + 1E+20)")]
    public void Python_WritesConstantsAsFloatingPointLiterals(string infix, string expected)
    {
        InfixExpressionParser.Parse(infix).ToPythonString().ShouldBe(expected);
    }

    // Python binds ** tighter than a minus sign, so -2 ** 2.0 is -4.
    [Theory]
    [InlineData("square(-2)", "((-2.0) ** 2.0)")]
    [InlineData("cube(-infinity)", "((-math.inf) ** 3.0)")]
    [InlineData("square(2)", "(2.0 ** 2.0)")]
    [InlineData("square(negate(x))", "((-x) ** 2.0)")]
    public void Python_ParenthesizesNegativeConstantsRaisedToAPower(string infix, string expected)
    {
        InfixExpressionParser.Parse(infix).ToPythonString().ShouldBe(expected);
    }

    // A variable with the name of a module, class or function used by the output would shadow it.
    [Fact]
    public void CodeFormatters_RenameVariablesThatShadowNamesUsedByTheOutput()
    {
        InfixExpressionParser.Parse("sin(Math)").ToCSharpString().ShouldBe("Math.Sin(_Math)");
        ExpressionDraft.Switch(ExpressionDraft.Variable("ArgumentException"), ("a", ExpressionDraft.Constant(1.0))).Build().ToCSharpString()
            .ShouldBe("(_ArgumentException switch { \"a\" => 1.0, _ => throw new ArgumentException(\"Unknown category.\") })");
        InfixExpressionParser.Parse("sigmoid(sigmoid)").ToCSharpString().ShouldBe("sigmoid(_sigmoid)");
        InfixExpressionParser.Parse("sin(math) + abs(abs)").ToPythonString().ShouldBe("(math.sin(_math) + abs(_abs))");
        InfixExpressionParser.Parse("sigmoid(sigmoid)").ToPythonString().ShouldBe("sigmoid(_sigmoid)");
    }

    // The same text is a literal in Python.
    [Fact]
    public void CSharp_ChoosesTheNumberOfEachCategory()
    {
        var names = CategoryTextTests.DifficultNames;
        var machine = new ColumnSchema("machine", names);
        var formula = ExpressionDraft.Parameter(by: machine, [.. names.Index().Select(entry => (entry.Item, (double)entry.Index))]) * ExpressionDraft.Variable("x");
        var code = formula.Build().ToCSharpString();

        foreach (var (index, name) in names.Index())
            EvaluateCSharp(code, x: 2.0, name).ShouldBe(2.0 * index, name);
        Should.Throw<System.Reflection.TargetInvocationException>(() => EvaluateCSharp(code, x: 2.0, "drill")).InnerException.ShouldBeOfType<ArgumentException>();
    }

    private static double EvaluateCSharp(string code, double x, string machine = "")
    {
        var source = $"using System; public static class Generated {{ public static double Evaluate(double x, string machine) => {code}; }}";
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path) is "System.Private.CoreLib.dll" or "System.Runtime.dll")
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            $"Generated{Guid.NewGuid():N}",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var stream = new MemoryStream();
        var result = compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty(code);

        // The type exists only in the assembly compiled above, so reflection is the only way to call it.
        var method = System.Reflection.Assembly.Load(stream.ToArray()).GetType("Generated")!.GetMethod("Evaluate")!;
        return (double)method.Invoke(null, [x, machine])!;
    }
}
