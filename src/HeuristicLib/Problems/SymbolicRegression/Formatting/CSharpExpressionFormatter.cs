namespace HEAL.HeuristicLib.SymbolicRegression;

public sealed class CSharpExpressionFormatter : ExpressionFormatter
{
    private static readonly HashSet<string> ReservedWords =
    [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class",
        "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event",
        "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if",
        "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new", "null",
        "object", "operator", "out", "override", "params", "private", "protected", "public", "readonly", "ref",
        "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch",
        "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using",
        "virtual", "void", "volatile", "while"
    ];

    // The output uses these names, which a variable of the same name would shadow.
    private static readonly HashSet<string> ReservedVariableNames = [.. ReservedWords, "Math", "sigmoid"];

    protected override string FormatVariable(string variableName) => SanitizeIdentifier(variableName, ReservedVariableNames);

    protected override string FormatConstant(double value)
    {
        if (double.IsNaN(value))
            return "double.NaN";
        if (double.IsPositiveInfinity(value))
            return "double.PositiveInfinity";
        if (double.IsNegativeInfinity(value))
            return "double.NegativeInfinity";

        // Without a decimal point or an exponent, the literal would be an integer.
        var literal = FormatRoundTripNumber(value);
        return literal.Contains('.') || literal.Contains('E') ? literal : $"{literal}.0";
    }

    protected override string FormatCustomSymbol(string name, IReadOnlyList<string> arguments) => FormatFunction(arguments, SanitizeIdentifier(name, ReservedWords));

    protected override string FormatOperation(FunctionSymbol symbol, IReadOnlyList<string> children) =>
        (symbol as BuiltInFunctionSymbol)?.Function switch
        {
            BuiltInFunction.Addition => FormatInfix(children, "+"),
            BuiltInFunction.Subtraction => FormatInfix(children, "-"),
            BuiltInFunction.Multiplication => FormatInfix(children, "*"),
            BuiltInFunction.Division => FormatInfix(children, "/"),
            BuiltInFunction.Negation => FormatNegation(children[0]),
            BuiltInFunction.Exponential => FormatFunction(children, "Math.Exp"),
            BuiltInFunction.Sine => FormatFunction(children, "Math.Sin"),
            BuiltInFunction.Cosine => FormatFunction(children, "Math.Cos"),
            BuiltInFunction.Tangent => FormatFunction(children, "Math.Tan"),
            BuiltInFunction.HyperbolicTangent => FormatFunction(children, "Math.Tanh"),
            BuiltInFunction.Logarithm => FormatFunction(children, "Math.Log"),
            BuiltInFunction.SquareRoot => FormatFunction(children, "Math.Sqrt"),
            BuiltInFunction.Absolute => FormatFunction(children, "Math.Abs"),
            BuiltInFunction.Square => $"Math.Pow({children[0]}, 2.0)",
            BuiltInFunction.Cube => $"Math.Pow({children[0]}, 3.0)",
            BuiltInFunction.CubeRoot => FormatFunction(children, "Math.Cbrt"),
            BuiltInFunction.Power => FormatFunction(children, "Math.Pow"),
            BuiltInFunction.Root => $"Math.Pow({children[0]}, 1.0 / {children[1]})",
            BuiltInFunction.AnalyticQuotient => FormatAnalyticQuotient(children),
            _ => FormatFunction(children, SanitizeIdentifier(symbol.Name, ReservedWords))
        };

    // The minus signs of a negated negative constant must not touch, because "--" is the decrement operator.
    private static string FormatNegation(string child)
    {
        return child.StartsWith('-') ? $"(-({child}))" : $"(-{child})";
    }

    private static string FormatAnalyticQuotient(IReadOnlyList<string> children) =>
        $"({children[0]} / Math.Sqrt(1.0 + ({children[1]} * {children[1]})))";
}

public static class CSharpExpressionFormattingExtensions
{
    extension(ExpressionTree expression)
    {
        public string ToCSharpString() => ExpressionFormatters.CSharp.Format(expression);
    }
}
