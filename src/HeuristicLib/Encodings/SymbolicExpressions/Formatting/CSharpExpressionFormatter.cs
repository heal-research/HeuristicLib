namespace HEAL.HeuristicLib.Encodings.SymbolicExpressions;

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

    protected override string FormatTerminal(string name) => SanitizeIdentifier(name, ReservedVariableNames);

    protected override string FormatOperation(OperationSymbol symbol, IReadOnlyList<string> children) =>
        symbol switch
        {
            AdditionSymbol => FormatInfix(children, "+"),
            SubtractionSymbol => FormatInfix(children, "-"),
            MultiplicationSymbol => FormatInfix(children, "*"),
            DivisionSymbol => FormatInfix(children, "/"),
            NegationSymbol => FormatNegation(children[0]),
            ExponentialSymbol => FormatFunction(children, "Math.Exp"),
            SineSymbol => FormatFunction(children, "Math.Sin"),
            CosineSymbol => FormatFunction(children, "Math.Cos"),
            TangentSymbol => FormatFunction(children, "Math.Tan"),
            HyperbolicTangentSymbol => FormatFunction(children, "Math.Tanh"),
            LogarithmSymbol => FormatFunction(children, "Math.Log"),
            SquareRootSymbol => FormatFunction(children, "Math.Sqrt"),
            AbsoluteSymbol => FormatFunction(children, "Math.Abs"),
            SquareSymbol => $"Math.Pow({children[0]}, 2.0)",
            CubeSymbol => $"Math.Pow({children[0]}, 3.0)",
            CubeRootSymbol => FormatFunction(children, "Math.Cbrt"),
            PowerSymbol => FormatFunction(children, "Math.Pow"),
            RootSymbol => $"Math.Pow({children[0]}, 1.0 / {children[1]})",
            AnalyticQuotientSymbol => FormatAnalyticQuotient(children),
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
