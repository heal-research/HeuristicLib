namespace HEAL.HeuristicLib.SymbolicRegression;

public abstract record TerminalExpressionNode : ExpressionNode
{
    private protected TerminalExpressionNode(TerminalSymbol symbol)
        : base(length: 1, depth: 1)
    {
    }

    public abstract override TerminalSymbol Symbol { get; }

    public override ExpressionNode GetChild(int index)
    {
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement)
    {
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    internal override ExpressionNode WithChangedChild(int index, ExpressionNode replacement)
    {
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    internal override ExpressionNode WithChildren(IReadOnlyDictionary<int, ExpressionNode> replacements)
    {
        if (replacements.Count != 0)
            throw new ArgumentException("A terminal node cannot have child replacements.", nameof(replacements));

        return this;
    }

}

public sealed record VariableExpressionNode : TerminalExpressionNode
{
    public VariableExpressionNode(VariableSymbol symbol, string variableName)
        : base(symbol)
    {
        Symbol = symbol;
        VariableName = ValidateVariableName(symbol, variableName);
    }

    public override VariableSymbol Symbol { get; }

    public string VariableName { get; }

    private static string ValidateVariableName(VariableSymbol symbol, string variableName)
    {
        if (string.IsNullOrWhiteSpace(variableName))
            throw new ArgumentException("Variable name must not be empty.", nameof(variableName));

        var variables = symbol.Variables.AsSpan();
        for (var i = 0; i < variables.Length; i++)
        {
            if (string.Equals(variables[i], variableName, StringComparison.Ordinal))
                return variableName;
        }

        throw new ArgumentException($"Variable symbol does not allow variable '{variableName}'.", nameof(variableName));
    }
}

public sealed record NumericConstantExpressionNode : TerminalExpressionNode
{
    public NumericConstantExpressionNode(ConstantSymbol symbol, double value)
        : base(symbol)
    {
        Symbol = symbol;
        Value = ValidateValue(symbol, value);
    }

    public override ConstantSymbol Symbol { get; }

    public double Value { get; }

    private static double ValidateValue(ConstantSymbol symbol, double value)
    {
#pragma warning disable S1244 // exact comparison is the intended semantics here
        if (symbol is FixedConstantSymbol fixedConstant && !value.Equals(fixedConstant.Value))
#pragma warning restore S1244
            throw new ArgumentException($"Fixed constant symbol '{fixedConstant.Name}' requires value {fixedConstant.Value}.", nameof(value));

        return value;
    }
}

public sealed record PayloadlessTerminalExpressionNode : TerminalExpressionNode
{
    public PayloadlessTerminalExpressionNode(PayloadlessTerminalSymbol symbol)
        : base(symbol)
    {
        Symbol = symbol;
    }

    public override PayloadlessTerminalSymbol Symbol { get; }
}
