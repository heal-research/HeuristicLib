namespace HEAL.HeuristicLib.SymbolicRegression;

public enum InfixConstantNotation
{
    /// <summary>
    /// Formats every number as an unmarked literal. Parsing the text cannot tell constants, parameters and shared
    /// parameters apart.
    /// </summary>
    NumericLiterals,

    /// <summary>
    /// Marks parameters as <c>param(value)</c>, or as <c>param(name, value)</c> if all uses of the name share the value.
    /// </summary>
    MarkParameters,

    /// <summary>Marks constants as <c>fixed(value)</c>, or as <c>fixed(name, value)</c> if they have a display name.</summary>
    MarkFixedConstants,

    /// <summary>
    /// Marks parameters and constants. Parsing the text restores which numbers are fixed, adjustable and shared. An
    /// integer appears as <c>int(value)</c> within its marker. Bounds are not part of the text.
    /// </summary>
    MarkAll
}

public sealed class InfixExpressionFormatter : ExpressionFormatter
{
    public InfixExpressionFormatter(InfixConstantNotation constantNotation = InfixConstantNotation.NumericLiterals)
    {
        if (constantNotation < InfixConstantNotation.NumericLiterals || constantNotation > InfixConstantNotation.MarkAll)
            throw new ArgumentOutOfRangeException(nameof(constantNotation));

        ConstantNotation = constantNotation;
    }

    public InfixConstantNotation ConstantNotation { get; }

    public string Format(ExpressionTree expression, InfixConstantNotation constantNotation) =>
        constantNotation == ConstantNotation
            ? Format(expression)
            : new InfixExpressionFormatter(constantNotation).Format(expression);

    protected override string FormatFixedValue(string? name, string value, bool isInteger) =>
        ConstantNotation is InfixConstantNotation.MarkFixedConstants or InfixConstantNotation.MarkAll
            ? Mark("fixed", name, value, isInteger)
            : value;

    protected override string FormatParameter(string? name, string value, bool isInteger) =>
        ConstantNotation is InfixConstantNotation.MarkParameters or InfixConstantNotation.MarkAll
            ? Mark("param", name, value, isInteger)
            : value;

    protected override string FormatCustomSymbol(string name, IReadOnlyList<string> arguments) => FormatFunction(arguments, FormatOperationName(name));

    protected override string FormatVariable(string variableName)
    {
        if (IsIdentifier(variableName) &&
            !variableName.Equals("nan", StringComparison.OrdinalIgnoreCase) &&
            !variableName.Equals("infinity", StringComparison.OrdinalIgnoreCase))
        {
            return variableName;
        }

        return QuoteIdentifier(variableName);
    }

    protected override string FormatOperation(FunctionSymbol symbol, IReadOnlyList<string> children)
    {
        return (symbol as BuiltInFunctionSymbol)?.Function switch
        {
            BuiltInFunction.Addition => FormatInfix(children, "+"),
            BuiltInFunction.Subtraction => FormatInfix(children, "-"),
            BuiltInFunction.Multiplication => FormatInfix(children, "*"),
            BuiltInFunction.Division => FormatInfix(children, "/"),
            _ when Symbols.ExtendedOperations.Contains(symbol) => FormatFunction(children, symbol.Name),
            _ => FormatFunction(children, FormatOperationName(symbol.Name))
        };
    }

    private string Mark(string marker, string? name, string value, bool isInteger)
    {
        var markedValue = isInteger ? $"int({value})" : value;
        return name is null ? $"{marker}({markedValue})" : $"{marker}({FormatVariable(name)}, {markedValue})";
    }

    private static string FormatOperationName(string name)
    {
        var hasOtherMeaning = Symbols.IsReservedName(name)
            || name.Equals("fixed", StringComparison.OrdinalIgnoreCase)
            || name.Equals("param", StringComparison.OrdinalIgnoreCase);
        return IsIdentifier(name) && !hasOtherMeaning ? name : QuoteIdentifier(name);
    }

    private static string QuoteIdentifier(string name) => $"`{name.Replace("`", "``", StringComparison.Ordinal)}`";

    // The parser reads other letters and digits only in backticks.
    private static bool IsIdentifier(string value)
    {
        if (value.Length == 0 || !(char.IsAsciiLetter(value[0]) || value[0] == '_'))
            return false;

        for (var i = 1; i < value.Length; i++)
        {
            if (!(char.IsAsciiLetterOrDigit(value[i]) || value[i] == '_'))
                return false;
        }

        return true;
    }
}

public static class InfixExpressionFormattingExtensions
{
    extension(ExpressionTree expression)
    {
        public string ToInfixString() => ExpressionFormatters.Infix.Format(expression);

        public string ToInfixString(InfixConstantNotation constantNotation) =>
            ExpressionFormatters.Infix.Format(expression, constantNotation);
    }
}
