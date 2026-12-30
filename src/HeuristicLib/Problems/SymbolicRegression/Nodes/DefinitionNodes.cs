namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Refers to an argument within the formula of a defined function.</summary>
internal sealed record ArgumentNode : ExpressionNode
{
    internal ArgumentNode(int index)
        : base(ArgumentSymbol.Instance)
    {
        Index = index;
    }

    internal int Index { get; }

    public override ExpressionNode GetChild(int index) => throw new ArgumentOutOfRangeException(nameof(index));

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement) => throw new ArgumentOutOfRangeException(nameof(index));

    internal override ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children) => this;
}

/// <summary>Refers to a parameter within the formula of a defined function by its position in the values of an occurrence.</summary>
internal sealed record LocalParameterNode : ExpressionNode
{
    internal LocalParameterNode(Symbol symbol, int slot)
        : base(symbol)
    {
        Slot = slot;
    }

    internal int Slot { get; }

    public override ExpressionNode GetChild(int index) => throw new ArgumentOutOfRangeException(nameof(index));

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement) => throw new ArgumentOutOfRangeException(nameof(index));

    internal override ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children) => this;
}

/// <summary>
/// Calls a function with parameters within the formula of another one. The occurrence of the outer function holds the
/// values of both, those of this call from <see cref="FirstSlot"/> on.
/// </summary>
internal sealed record NestedFunctionNode : ExpressionNode
{
    private readonly ValueArray<ExpressionNode> children;

    internal NestedFunctionNode(Symbol symbol, ImmutableArray<ExpressionNode> children, int firstSlot)
        : base(symbol, children)
    {
        this.children = children;
        FirstSlot = firstSlot;
    }

    internal int FirstSlot { get; }

    public override ExpressionNode GetChild(int index) => children.GetChild(index);

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement) =>
        children.TryReplaceChild(index, replacement, out var changed) ? new NestedFunctionNode(Symbol, changed, FirstSlot) : this;

    internal override ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children) =>
        this.children.TryReplaceChildren(children, out var changed) ? new NestedFunctionNode(Symbol, changed, FirstSlot) : this;
}
