using System.Globalization;
using System.Text;

namespace HEAL.HeuristicLib.SymbolicRegression;

public sealed class LatexExpressionFormatter : ExpressionFormatter
{
    // A doubled brace stands for one in the output.
    private static readonly Dictionary<FunctionSymbol, string> Notations = new()
    {
        [Symbols.Addition] = "({0} + {1})",
        [Symbols.Subtraction] = "({0} - {1})",
        [Symbols.Multiplication] = "({0} \\cdot {1})",
        [Symbols.Division] = "\\frac{{{0}}}{{{1}}}",
        [Symbols.Negation] = "-{0}",
        [Symbols.Exponential] = "\\exp\\left({0}\\right)",
        [Symbols.Sine] = "\\sin\\left({0}\\right)",
        [Symbols.Cosine] = "\\cos\\left({0}\\right)",
        [Symbols.Tangent] = "\\tan\\left({0}\\right)",
        [Symbols.HyperbolicTangent] = "\\tanh\\left({0}\\right)",
        [Symbols.Logarithm] = "\\log\\left({0}\\right)",
        [Symbols.SquareRoot] = "\\sqrt{{{0}}}",
        [Symbols.Absolute] = "\\left|{0}\\right|",
        [Symbols.Square] = "\\left({0}\\right)^2",
        [Symbols.Cube] = "\\left({0}\\right)^3",
        [Symbols.CubeRoot] = "\\sqrt[3]{{{0}}}",
        [Symbols.Power] = "\\left({0}\\right)^{{{1}}}",
        [Symbols.Root] = "\\sqrt[{{{1}}}]{{{0}}}",
        [Symbols.AnalyticQuotient] = "\\frac{{{0}}}{{\\sqrt{{1 + \\left({1}\\right)^2}}}}",
        [Symbols.Reciprocal] = "\\frac{{1}}{{{0}}}",
        [Symbols.Minimum] = "\\min\\left({0}, {1}\\right)",
        [Symbols.Maximum] = "\\max\\left({0}, {1}\\right)",
        [Symbols.Exp2] = "2^{{{0}}}",
        [Symbols.Log2] = "\\log_{{2}}\\left({0}\\right)",
        [Symbols.Log10] = "\\log_{{10}}\\left({0}\\right)",
        [Symbols.Asin] = "\\arcsin\\left({0}\\right)",
        [Symbols.Acos] = "\\arccos\\left({0}\\right)",
        [Symbols.Atan] = "\\arctan\\left({0}\\right)",
        [Symbols.Sinh] = "\\sinh\\left({0}\\right)",
        [Symbols.Cosh] = "\\cosh\\left({0}\\right)",
        [Symbols.Floor] = "\\left\\lfloor {0} \\right\\rfloor",
        [Symbols.Ceil] = "\\left\\lceil {0} \\right\\rceil",
        [Symbols.Min] = "\\min\\left({0}\\right)",
        [Symbols.Max] = "\\max\\left({0}\\right)",
        [Symbols.Norm] = "\\left\\|{0}\\right\\|",
        [Symbols.Dot] = "({0} \\cdot {1})",
        [Symbols.Equal] = "({0} = {1})",
        [Symbols.NotEqual] = "({0} \\ne {1})",
        [Symbols.Less] = "({0} < {1})",
        [Symbols.LessEqual] = "({0} \\le {1})",
        [Symbols.Greater] = "({0} > {1})",
        [Symbols.GreaterEqual] = "({0} \\ge {1})",
        [Symbols.And] = "({0} \\land {1})",
        [Symbols.Or] = "({0} \\lor {1})",
        [Symbols.Xor] = "({0} \\oplus {1})",
        [Symbols.Not] = "\\lnot {0}"
    };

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

    protected override string FormatSelection(ExpressionNode array, string formattedArray, Index index) => FormatSubscript(array, formattedArray, FormatSignedPosition(index));

    protected override string FormatSelection(ExpressionNode array, string formattedArray, Range range) => FormatSubscript(array, formattedArray, FormatSignedPosition(range));

    // Two subscripts in a row are an error in LaTeX, and that of a fraction would belong to its denominator.
    private static string FormatSubscript(ExpressionNode array, string formattedArray, string position)
    {
        return array.Symbol is VariableSymbol ? $"{formattedArray}_{{{position}}}" : $"\\left({formattedArray}\\right)_{{{position}}}";
    }

    protected override bool HasSwitchNotation => true;

    protected override string FormatSwitch(string category, IReadOnlyList<(string Category, string Value)> values, string? otherwise)
    {
        var lines = values.Select(entry => $"{entry.Value} & {category} = \\mathrm{{{Escape(entry.Category)}}}");
        if (otherwise is not null)
            lines = lines.Append($"{otherwise} & \\mathrm{{otherwise}}");

        return $"\\begin{{cases}} {string.Join(" \\\\ ", lines)} \\end{{cases}}";
    }

    protected override string FormatOperation(FunctionSymbol symbol, IReadOnlyList<string> children)
    {
        return Notations.TryGetValue(symbol, out var notation) ? FormatNotation(children, notation) : FormatCustomSymbol(symbol.Name, children);
    }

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
