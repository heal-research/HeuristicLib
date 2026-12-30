using System.Globalization;
using System.Text;

namespace HEAL.HeuristicLib.SymbolicRegression;

public sealed class LatexExpressionFormatter : ExpressionFormatter
{
    protected override string FormatVariable(string variableName) => $"\\mathrm{{{Escape(variableName)}}}";

    protected override string FormatConstant(double value)
    {
        if (double.IsNaN(value))
            return "\\mathrm{NaN}";
        if (double.IsPositiveInfinity(value))
            return "\\infty";
        if (double.IsNegativeInfinity(value))
            return "-\\infty";

        var formatted = FormatRoundTripNumber(value);
        var exponentSeparator = formatted.IndexOf('E');
        if (exponentSeparator < 0)
            return formatted;

        var mantissa = formatted[..exponentSeparator];
        var exponent = int.Parse(formatted[(exponentSeparator + 1)..], CultureInfo.InvariantCulture);
        return $"{mantissa} \\times 10^{{{exponent}}}";
    }

    protected override string FormatCustomSymbol(string name, IReadOnlyList<string> arguments) => $"\\operatorname{{{Escape(name)}}}\\left({string.Join(", ", arguments)}\\right)";

    protected override string FormatOperation(FunctionSymbol symbol, IReadOnlyList<string> children) =>
        (symbol as BuiltInFunctionSymbol)?.Function switch
        {
            BuiltInFunction.Addition => FormatInfix(children, "+"),
            BuiltInFunction.Subtraction => FormatInfix(children, "-"),
            BuiltInFunction.Multiplication => FormatInfix(children, "\\cdot"),
            BuiltInFunction.Division => $"\\frac{{{children[0]}}}{{{children[1]}}}",
            BuiltInFunction.Negation => $"-{children[0]}",
            BuiltInFunction.Exponential => $"\\exp\\left({children[0]}\\right)",
            BuiltInFunction.Sine => FormatNamedFunction(children, "sin"),
            BuiltInFunction.Cosine => FormatNamedFunction(children, "cos"),
            BuiltInFunction.Tangent => FormatNamedFunction(children, "tan"),
            BuiltInFunction.HyperbolicTangent => FormatNamedFunction(children, "tanh"),
            BuiltInFunction.Logarithm => FormatNamedFunction(children, "log"),
            BuiltInFunction.SquareRoot => $"\\sqrt{{{children[0]}}}",
            BuiltInFunction.Absolute => $"\\left|{children[0]}\\right|",
            BuiltInFunction.Square => $"\\left({children[0]}\\right)^2",
            BuiltInFunction.Cube => $"\\left({children[0]}\\right)^3",
            BuiltInFunction.CubeRoot => $"\\sqrt[3]{{{children[0]}}}",
            BuiltInFunction.Power => $"\\left({children[0]}\\right)^{{{children[1]}}}",
            BuiltInFunction.Root => $"\\sqrt[{{{children[1]}}}]{{{children[0]}}}",
            BuiltInFunction.AnalyticQuotient => FormatAnalyticQuotient(children),
            _ => $"\\operatorname{{{Escape(symbol.Name)}}}\\left({string.Join(", ", children)}\\right)"
        };

    private static string FormatNamedFunction(IReadOnlyList<string> children, string name) =>
        $"\\{name}\\left({children[0]}\\right)";

    private static string FormatAnalyticQuotient(IReadOnlyList<string> children) =>
        $"\\frac{{{children[0]}}}{{\\sqrt{{1 + \\left({children[1]}\\right)^2}}}}";

    private static string Escape(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            builder.Append(character switch
            {
                '\\' => "\\backslash{}",
                '{' => "\\{",
                '}' => "\\}",
                '_' => "\\_",
                '%' => "\\%",
                '$' => "\\$",
                '#' => "\\#",
                '&' => "\\&",
                '^' => "\\^{}",
                '~' => "\\~{}",
                ' ' => "\\ ",
                _ => character.ToString()
            });
        }

        return builder.ToString();
    }
}

public static class LatexExpressionFormattingExtensions
{
    extension(ExpressionTree expression)
    {
        public string ToLatexString() => ExpressionFormatters.Latex.Format(expression);
    }
}
