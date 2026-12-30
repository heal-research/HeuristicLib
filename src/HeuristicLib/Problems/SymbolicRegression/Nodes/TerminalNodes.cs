namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>An occurrence of a constant or of a named parameter, whose value is found on the symbol or the expression.</summary>
internal sealed record TerminalNode : ExpressionNode
{
    internal TerminalNode(Symbol symbol)
        : base(symbol, isSharedParameter: symbol is IParameterSymbol)
    {
    }

    public override ExpressionNode GetChild(int index) => throw new ArgumentOutOfRangeException(nameof(index));

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement) => throw new ArgumentOutOfRangeException(nameof(index));

    internal override ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children) => this;
}

internal sealed record TerminalValueNode<TNodeValue> : ExpressionNode<TNodeValue>
{
    internal TerminalValueNode(Symbol symbol, TNodeValue value)
        : base(symbol, value)
    {
    }

    public override ExpressionNode GetChild(int index) => throw new ArgumentOutOfRangeException(nameof(index));

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement) => throw new ArgumentOutOfRangeException(nameof(index));

    internal override ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children) => this;

    internal override ExpressionNode WithValue(TNodeValue value) => new TerminalValueNode<TNodeValue>(Symbol, value);
}
