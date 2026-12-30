using System.Globalization;
using System.Text;

namespace HEAL.HeuristicLib.SymbolicRegression;

public interface IExpressionFormatter
{
    string Format(ExpressionTree expression);
}

public abstract class ExpressionFormatter : IExpressionFormatter
{
    public string Format(ExpressionTree expression)
    {
        var variableNames = expression.TraversePreOrder()
            .OfType<ExpressionNode<string>>()
            .Where(node => node.Symbol is VariableSymbol)
            .Select(node => node.Value);
        return Format(expression.Root, expression, CreateVariableFormats(variableNames));
    }

    protected virtual string FormatVariable(string variableName) => variableName;

    protected virtual string FormatConstant(double value) => FormatNumber(value);

    protected virtual string FormatConstant(bool value) => value ? "true" : "false";

    /// <summary>Marks a formatted constant. The default returns the bare value.</summary>
    /// <param name="name">The display name, or <see langword="null"/>.</param>
    /// <param name="value">The formatted value.</param>
    /// <param name="isInteger">Whether the constant is an <see cref="int"/>, which evaluates like the floating-point number.</param>
    protected virtual string FormatFixedValue(string? name, string value, bool isInteger) => value;

    /// <summary>Marks the formatted current value of a parameter. The default returns the bare value.</summary>
    /// <param name="name">The name that identifies the value within its scope, or <see langword="null"/>.</param>
    /// <param name="value">The formatted value.</param>
    /// <param name="isInteger">Whether the parameter is an <see cref="int"/>, which evaluates like the floating-point number.</param>
    protected virtual string FormatParameter(string? name, string value, bool isInteger) => value;

    /// <summary>Formats a function. The values of the parameters inside a defined function follow its children.</summary>
    protected abstract string FormatOperation(FunctionSymbol symbol, IReadOnlyList<string> children);

    /// <summary>Formats an occurrence of a custom symbol as a call with the stored value and the children.</summary>
    protected virtual string FormatCustomSymbol(string name, IReadOnlyList<string> arguments) => FormatFunction(arguments, name);

    protected static string FormatFunction(IReadOnlyList<string> children, string functionName) =>
        $"{functionName}({string.Join(", ", children)})";

    protected static string FormatInfix(IReadOnlyList<string> children, string operation) =>
        $"({children[0]} {operation} {children[1]})";

    protected static string FormatNumber(double value) => value.ToString("G17", CultureInfo.InvariantCulture);

    protected static string FormatRoundTripNumber(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    protected static string SanitizeIdentifier(string value, ISet<string>? reservedWords = null)
    {
        var builder = new StringBuilder(value.Length + 1);
        foreach (var character in value)
            builder.Append(char.IsLetterOrDigit(character) || character == '_' ? character : '_');

        if (builder.Length == 0 || char.IsDigit(builder[0]))
            builder.Insert(0, '_');

        var identifier = builder.ToString();
        return reservedWords?.Contains(identifier) == true ? $"_{identifier}" : identifier;
    }

    private string Format(ExpressionNode node, ExpressionTree expression, IReadOnlyDictionary<string, string> variableFormats)
    {
        switch (node.Symbol)
        {
            case VariableSymbol when node is ExpressionNode<string> variable:
                return variableFormats[variable.Value];
            case ConstantSymbol<bool> constant:
                return FormatFixedValue(constant.DisplayName, FormatConstant(constant.Value), isInteger: false);
            case ConstantSymbol<int> constant:
                return FormatFixedValue(constant.DisplayName, FormatConstant(constant.Value), isInteger: true);
            case ConstantSymbol<double> constant:
                return FormatFixedValue(constant.DisplayName, FormatConstant(constant.Value), isInteger: false);
            case ParameterSymbol parameter when expression.GetNumber(node) is double value:
                return FormatParameter(parameter.ParameterName, FormatConstant(value), parameter.IsInteger);
        }

        var children = Enumerable.Range(0, node.Arity).Select(index => Format(node.GetChild(index), expression, variableFormats));
        if (node.Symbol is not FunctionSymbol function)
            return FormatCustomSymbol(node.Name, [node.ValueText, .. children]);

        var localValues = node is ParameterizedFunctionNode occurrence
            ? function.LocalParameters.Zip(occurrence.LocalValues, (parameter, value) => FormatParameter(parameter.Declaration.ParameterName, FormatConstant(value), parameter.Declaration.IsInteger))
            : [];
        return FormatOperation(function, [.. children, .. localValues]);
    }

    private Dictionary<string, string> CreateVariableFormats(IEnumerable<string> variableNames)
    {
        var formats = new Dictionary<string, string>(StringComparer.Ordinal);
        var usedFormats = new HashSet<string>(StringComparer.Ordinal);
        foreach (var variableName in variableNames.Distinct(StringComparer.Ordinal))
        {
            var baseFormat = FormatVariable(variableName);
            var format = baseFormat;
            var suffix = 2;
            while (!usedFormats.Add(format))
                format = $"{baseFormat}_{suffix++}";

            formats.Add(variableName, format);
        }

        return formats;
    }
}

public static class ExpressionFormatters
{
    public static InfixExpressionFormatter Infix { get; } = new();
    public static IExpressionFormatter CSharp { get; } = new CSharpExpressionFormatter();
    public static IExpressionFormatter Python { get; } = new PythonExpressionFormatter();
    public static IExpressionFormatter Latex { get; } = new LatexExpressionFormatter();
}
