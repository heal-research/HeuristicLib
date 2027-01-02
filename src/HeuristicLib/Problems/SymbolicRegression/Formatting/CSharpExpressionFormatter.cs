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

    private static readonly Dictionary<FunctionSymbol, string> Notations = new()
    {
        [Symbols.Addition] = "({0} + {1})",
        [Symbols.Subtraction] = "({0} - {1})",
        [Symbols.Multiplication] = "({0} * {1})",
        [Symbols.Division] = "({0} / {1})",
        [Symbols.Negation] = "(-{0})",
        [Symbols.Exponential] = "Math.Exp({0})",
        [Symbols.Sine] = "Math.Sin({0})",
        [Symbols.Cosine] = "Math.Cos({0})",
        [Symbols.Tangent] = "Math.Tan({0})",
        [Symbols.HyperbolicTangent] = "Math.Tanh({0})",
        [Symbols.Logarithm] = "Math.Log({0})",
        [Symbols.SquareRoot] = "Math.Sqrt({0})",
        [Symbols.Absolute] = "Math.Abs({0})",
        [Symbols.Square] = "Math.Pow({0}, 2.0)",
        [Symbols.Cube] = "Math.Pow({0}, 3.0)",
        [Symbols.CubeRoot] = "Math.Cbrt({0})",
        [Symbols.Power] = "Math.Pow({0}, {1})",
        [Symbols.Root] = "Math.Pow({0}, 1.0 / {1})",
        [Symbols.AnalyticQuotient] = "({0} / Math.Sqrt(1.0 + ({1} * {1})))",
        [Symbols.FMod] = "({0} % {1})",
        [Symbols.Minimum] = "Math.Min({0}, {1})",
        [Symbols.Maximum] = "Math.Max({0}, {1})",
        [Symbols.Exp2] = "double.Exp2({0})",
        [Symbols.Log2] = "Math.Log2({0})",
        [Symbols.Log10] = "Math.Log10({0})",
        [Symbols.Asin] = "Math.Asin({0})",
        [Symbols.Acos] = "Math.Acos({0})",
        [Symbols.Atan] = "Math.Atan({0})",
        [Symbols.Atan2] = "Math.Atan2({0}, {1})",
        [Symbols.Hypot] = "double.Hypot({0}, {1})",
        [Symbols.Degrees] = "double.RadiansToDegrees({0})",
        [Symbols.Radians] = "double.DegreesToRadians({0})",
        [Symbols.Sinh] = "Math.Sinh({0})",
        [Symbols.Cosh] = "Math.Cosh({0})",
        [Symbols.Asinh] = "Math.Asinh({0})",
        [Symbols.Acosh] = "Math.Acosh({0})",
        [Symbols.Atanh] = "Math.Atanh({0})",
        [Symbols.Floor] = "Math.Floor({0})",
        [Symbols.Ceil] = "Math.Ceiling({0})",
        [Symbols.Trunc] = "Math.Truncate({0})",
        [Symbols.Round] = "Math.Round({0})",
        [Symbols.Equal] = "({0} == {1})",
        [Symbols.NotEqual] = "({0} != {1})",
        [Symbols.Less] = "({0} < {1})",
        [Symbols.LessEqual] = "({0} <= {1})",
        [Symbols.Greater] = "({0} > {1})",
        [Symbols.GreaterEqual] = "({0} >= {1})",
        [Symbols.And] = "({0} && {1})",
        [Symbols.Or] = "({0} || {1})",
        [Symbols.Xor] = "({0} ^ {1})",
        [Symbols.Not] = "(!{0})",
        [Symbols.IsFinite] = "double.IsFinite({0})",
        [Symbols.IsNaN] = "double.IsNaN({0})",
        [Symbols.IsInfinity] = "double.IsInfinity({0})",
        [Symbols.Where] = "({0} ? {1} : {2})",
        [Symbols.If] = "({0} ? {1} : {2})"
    };

    // The output uses these names, which a variable of the same name would shadow.
    private static readonly HashSet<string> ReservedVariableNames = [.. ReservedWords, "Math", "ArgumentException", .. GetWrittenNames(Notations)];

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

    protected override bool HasSwitchNotation => true;

    protected override string FormatSwitch(string category, IReadOnlyList<(string Category, string Value)> values, string? otherwise)
    {
        var entries = values.Select(entry => $"{FormatStringLiteral(entry.Category)} => {entry.Value}");
        return $"({category} switch {{ {string.Join(", ", entries)}, _ => {otherwise ?? "throw new ArgumentException(\"Unknown category.\")"} }})";
    }

    protected override string FormatOperation(FunctionSymbol symbol, IReadOnlyList<string> children)
    {
        // The minus signs of a negated negative constant must not touch, because "--" is the decrement operator.
        if (symbol == Symbols.Negation && children[0].StartsWith('-'))
            return $"(-({children[0]}))";

        return Notations.TryGetValue(symbol, out var notation)
            ? FormatNotation(children, notation)
            : FormatFunction(children, SanitizeIdentifier(symbol.Name, ReservedWords));
    }
}

public static class CSharpExpressionFormattingExtensions
{
    extension(ExpressionTree expression)
    {
        public string ToCSharpString() => ExpressionFormatters.CSharp.Format(expression);
    }
}
