using System.Globalization;

namespace HEAL.HeuristicLib.SymbolicRegression;

public sealed class PythonExpressionFormatter : ExpressionFormatter
{
    private static readonly HashSet<string> ReservedWords =
    [
        "False", "None", "True", "and", "as", "assert", "async", "await", "break", "class", "continue",
        "def", "del", "elif", "else", "except", "finally", "for", "from", "global", "if", "import", "in",
        "is", "lambda", "nonlocal", "not", "or", "pass", "raise", "return", "try", "while", "with", "yield"
    ];

    private static readonly Dictionary<FunctionSymbol, string> Notations = new()
    {
        [Symbols.Addition] = "({0} + {1})",
        [Symbols.Subtraction] = "({0} - {1})",
        [Symbols.Multiplication] = "({0} * {1})",
        [Symbols.Division] = "({0} / {1})",
        [Symbols.Negation] = "(-{0})",
        [Symbols.Exponential] = "math.exp({0})",
        [Symbols.Sine] = "math.sin({0})",
        [Symbols.Cosine] = "math.cos({0})",
        [Symbols.Tangent] = "math.tan({0})",
        [Symbols.HyperbolicTangent] = "math.tanh({0})",
        [Symbols.Logarithm] = "math.log({0})",
        [Symbols.SquareRoot] = "math.sqrt({0})",
        [Symbols.Absolute] = "abs({0})",
        [Symbols.Square] = "({0} ** 2.0)",
        [Symbols.Cube] = "({0} ** 3.0)",
        [Symbols.CubeRoot] = "math.cbrt({0})",
        [Symbols.Power] = "math.pow({0}, {1})",
        [Symbols.Root] = "math.pow({0}, 1.0 / {1})",
        [Symbols.AnalyticQuotient] = "({0} / math.sqrt(1.0 + ({1} * {1})))",
        [Symbols.FloorDivide] = "({0} // {1})",
        [Symbols.Remainder] = "({0} % {1})",
        [Symbols.FMod] = "math.fmod({0}, {1})",
        [Symbols.Exp2] = "math.exp2({0})",
        [Symbols.Expm1] = "math.expm1({0})",
        [Symbols.Log2] = "math.log2({0})",
        [Symbols.Log10] = "math.log10({0})",
        [Symbols.Log1p] = "math.log1p({0})",
        [Symbols.Asin] = "math.asin({0})",
        [Symbols.Acos] = "math.acos({0})",
        [Symbols.Atan] = "math.atan({0})",
        [Symbols.Atan2] = "math.atan2({0}, {1})",
        [Symbols.Hypot] = "math.hypot({0}, {1})",
        [Symbols.Degrees] = "math.degrees({0})",
        [Symbols.Radians] = "math.radians({0})",
        [Symbols.Sinh] = "math.sinh({0})",
        [Symbols.Cosh] = "math.cosh({0})",
        [Symbols.Asinh] = "math.asinh({0})",
        [Symbols.Acosh] = "math.acosh({0})",
        [Symbols.Atanh] = "math.atanh({0})",
        [Symbols.Floor] = "math.floor({0})",
        [Symbols.Ceil] = "math.ceil({0})",
        [Symbols.Trunc] = "math.trunc({0})",
        [Symbols.Round] = "round({0})",
        [Symbols.Equal] = "({0} == {1})",
        [Symbols.NotEqual] = "({0} != {1})",
        [Symbols.Less] = "({0} < {1})",
        [Symbols.LessEqual] = "({0} <= {1})",
        [Symbols.Greater] = "({0} > {1})",
        [Symbols.GreaterEqual] = "({0} >= {1})",
        [Symbols.And] = "({0} and {1})",
        [Symbols.Or] = "({0} or {1})",
        [Symbols.Xor] = "({0} != {1})",
        [Symbols.Not] = "(not {0})",
        [Symbols.IsFinite] = "math.isfinite({0})",
        [Symbols.IsNaN] = "math.isnan({0})",
        [Symbols.IsInfinity] = "math.isinf({0})",
        [Symbols.Where] = "({1} if {0} else {2})",
        [Symbols.If] = "({1} if {0} else {2})"
    };

    // The output uses these names, which a variable of the same name would shadow.
    private static readonly HashSet<string> ReservedVariableNames =
    [
        .. ReservedWords, "math", "abs", "round", .. GetWrittenNames(Notations)
    ];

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

    protected override string FormatSelection(ExpressionNode array, string formattedArray, Index index) => $"{formattedArray}[{FormatSignedPosition(index)}]";

    protected override string FormatSelection(ExpressionNode array, string formattedArray, Range range) => $"{formattedArray}[{FormatSignedPosition(range)}]";

    protected override bool HasSwitchNotation => true;

    protected override string FormatSwitch(string category, IReadOnlyList<(string Category, string Value)> values, string? otherwise)
    {
        // A dictionary calculates all of its values, and Python throws for one such as the logarithm of a negative number. Unless
        // all are plain numbers, each becomes a function that only runs for its category. A column can have the name NaN.
        var hasOnlyNumbers = values.Select(entry => entry.Value).Append(otherwise ?? "0")
            .All(value => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number));
        var (start, end) = hasOnlyNumbers ? ("", "") : ("lambda: ", "()");
        var entries = values.Select(entry => $"{FormatStringLiteral(entry.Category)}: {start}{entry.Value}");
        var choice = otherwise is null ? $"[{category}]" : $".get({category}, {start}{otherwise})";
        return $"{{{string.Join(", ", entries)}}}{choice}{end}";
    }

    protected override string FormatOperation(FunctionSymbol symbol, IReadOnlyList<string> children)
    {
        // The power operator binds tighter than a minus sign, so a negative base needs its own parentheses.
        if ((symbol == Symbols.Square || symbol == Symbols.Cube) && children[0].StartsWith('-'))
            children = [$"({children[0]})"];

        return Notations.TryGetValue(symbol, out var notation)
            ? FormatNotation(children, notation)
            : FormatFunction(children, SanitizeIdentifier(symbol.Name, ReservedWords));
    }
}

public static class PythonExpressionFormattingExtensions
{
    extension(ExpressionTree expression)
    {
        public string ToPythonString() => ExpressionFormatters.Python.Format(expression);
    }
}
