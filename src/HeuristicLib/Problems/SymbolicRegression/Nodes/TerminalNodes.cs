namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>An occurrence that stores nothing. A constant has its value on the symbol, a named parameter on the expression.</summary>
internal sealed record TerminalNode : ExpressionNode
{
    internal TerminalNode(Symbol symbol)
        : base(symbol, isSharedParameter: symbol is ParameterSymbol)
    {
    }

    public override ExpressionNode GetChild(int index) => throw new ArgumentOutOfRangeException(nameof(index));

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement) => throw new ArgumentOutOfRangeException(nameof(index));

    internal override ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children) => this;
}

internal sealed record TerminalValueNode<TNodeValue> : ExpressionNode<TNodeValue>
    where TNodeValue : IEquatable<TNodeValue>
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
