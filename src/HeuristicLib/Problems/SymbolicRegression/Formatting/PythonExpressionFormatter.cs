namespace HEAL.HeuristicLib.SymbolicRegression;

public sealed class PythonExpressionFormatter : ExpressionFormatter
{
    private static readonly HashSet<string> ReservedWords =
    [
        "False", "None", "True", "and", "as", "assert", "async", "await", "break", "class", "continue",
        "def", "del", "elif", "else", "except", "finally", "for", "from", "global", "if", "import", "in",
        "is", "lambda", "nonlocal", "not", "or", "pass", "raise", "return", "try", "while", "with", "yield"
    ];

    // The output uses these names, which a variable of the same name would shadow.
    private static readonly HashSet<string> ReservedVariableNames = [.. ReservedWords, "math", "abs", "sigmoid"];

    protected override string FormatVariable(string variableName) => SanitizeIdentifier(variableName, ReservedVariableNames);

    protected override string FormatConstant(double value)
    {
        if (double.IsNaN(value))
            return "math.nan";
        if (double.IsPositiveInfinity(value))
            return "math.inf";
        if (double.IsNegativeInfinity(value))
            return "-math.inf";

        // Without a decimal point or an exponent, the literal would be an integer.
        var literal = FormatNumber(value);
        return literal.Contains('.') || literal.Contains('E') ? literal : $"{literal}.0";
    }

    protected override string FormatConstant(bool value) => value ? "True" : "False";

    protected override string FormatCustomSymbol(string name, IReadOnlyList<string> arguments) => FormatFunction(arguments, SanitizeIdentifier(name, ReservedWords));

    protected override string FormatOperation(FunctionSymbol symbol, IReadOnlyList<string> children) =>
        (symbol as BuiltInFunctionSymbol)?.Function switch
        {
            BuiltInFunction.Addition => FormatInfix(children, "+"),
            BuiltInFunction.Subtraction => FormatInfix(children, "-"),
            BuiltInFunction.Multiplication => FormatInfix(children, "*"),
            BuiltInFunction.Division => FormatInfix(children, "/"),
            BuiltInFunction.Negation => $"(-{children[0]})",
            BuiltInFunction.Exponential => FormatFunction(children, "math.exp"),
            BuiltInFunction.Sine => FormatFunction(children, "math.sin"),
            BuiltInFunction.Cosine => FormatFunction(children, "math.cos"),
            BuiltInFunction.Tangent => FormatFunction(children, "math.tan"),
            BuiltInFunction.HyperbolicTangent => FormatFunction(children, "math.tanh"),
            BuiltInFunction.Logarithm => FormatFunction(children, "math.log"),
            BuiltInFunction.SquareRoot => FormatFunction(children, "math.sqrt"),
            BuiltInFunction.Absolute => FormatFunction(children, "abs"),
            BuiltInFunction.Square => FormatPower(children[0], "2.0"),
            BuiltInFunction.Cube => FormatPower(children[0], "3.0"),
            BuiltInFunction.CubeRoot => FormatFunction(children, "math.cbrt"),
            BuiltInFunction.Power => FormatFunction(children, "math.pow"),
            BuiltInFunction.Root => $"math.pow({children[0]}, 1.0 / {children[1]})",
            BuiltInFunction.AnalyticQuotient => FormatAnalyticQuotient(children),
            _ => FormatFunction(children, SanitizeIdentifier(symbol.Name, ReservedWords))
        };

    // The power operator binds tighter than a minus sign, so a negative base needs its own parentheses.
    private static string FormatPower(string value, string exponent)
    {
        return value.StartsWith('-') ? $"(({value}) ** {exponent})" : $"({value} ** {exponent})";
    }

    private static string FormatAnalyticQuotient(IReadOnlyList<string> children) =>
        $"({children[0]} / math.sqrt(1.0 + ({children[1]} * {children[1]})))";
}

public static class PythonExpressionFormattingExtensions
{
    extension(ExpressionTree expression)
    {
        public string ToPythonString() => ExpressionFormatters.Python.Format(expression);
    }
}
