namespace HEAL.HeuristicLib.SymbolicRegression;

internal sealed record UnaryFunctionNode : ExpressionNode
{
    private readonly ExpressionNode child;

    internal UnaryFunctionNode(Symbol symbol, ExpressionNode child)
        : base(symbol, child)
    {
        this.child = child;
    }

    public override ExpressionNode GetChild(int index)
    {
        return index == 0
            ? child
            : throw new ArgumentOutOfRangeException(nameof(index));
    }

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement)
    {
        if (index != 0)
            throw new ArgumentOutOfRangeException(nameof(index));

        return child.Equals(replacement)
            ? this
            : new UnaryFunctionNode(Symbol, replacement);
    }

    internal override ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children)
    {
        return ReferenceEquals(child, children[0])
            ? this
            : new UnaryFunctionNode(Symbol, children[0]);
    }
}

internal sealed record BinaryFunctionNode : ExpressionNode
{
    private readonly ExpressionNode left;
    private readonly ExpressionNode right;

    internal BinaryFunctionNode(Symbol symbol, ExpressionNode left, ExpressionNode right)
        : base(symbol, left, right)
    {
        this.left = left;
        this.right = right;
    }

    public override ExpressionNode GetChild(int index)
    {
        return index switch
        {
            0 => left,
            1 => right,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement)
    {
        return index switch
        {
            0 when left.Equals(replacement) => this,
            0 => new BinaryFunctionNode(Symbol, replacement, right),
            1 when right.Equals(replacement) => this,
            1 => new BinaryFunctionNode(Symbol, left, replacement),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }

    internal override ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children)
    {
        return ReferenceEquals(left, children[0]) && ReferenceEquals(right, children[1])
            ? this
            : new BinaryFunctionNode(Symbol, children[0], children[1]);
    }
}

internal sealed record NaryFunctionNode : ExpressionNode
{
    private readonly ValueArray<ExpressionNode> children;

    internal NaryFunctionNode(Symbol symbol, ImmutableArray<ExpressionNode> children)
        : base(symbol, children)
    {
        this.children = children;
    }

    public override ExpressionNode GetChild(int index) => children.GetChild(index);

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement) =>
        children.TryReplaceChild(index, replacement, out var changed) ? new NaryFunctionNode(Symbol, changed) : this;

    internal override ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children) =>
        this.children.TryReplaceChildren(children, out var changed) ? new NaryFunctionNode(Symbol, changed) : this;
}

internal sealed record BranchValueNode<TNodeValue> : ExpressionNode<TNodeValue>
    where TNodeValue : IEquatable<TNodeValue>
{
    private readonly ValueArray<ExpressionNode> children;

    internal BranchValueNode(Symbol symbol, TNodeValue value, ImmutableArray<ExpressionNode> children)
        : base(symbol, value, children)
    {
        this.children = children;
    }

    public override ExpressionNode GetChild(int index) => children.GetChild(index);

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement) =>
        children.TryReplaceChild(index, replacement, out var changed) ? new BranchValueNode<TNodeValue>(Symbol, Value, changed) : this;

    internal override ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children) =>
        this.children.TryReplaceChildren(children, out var changed) ? new BranchValueNode<TNodeValue>(Symbol, Value, changed) : this;

    internal override ExpressionNode WithValue(TNodeValue value) => new BranchValueNode<TNodeValue>(Symbol, value, children.AsImmutableArray());
}

/// <summary>An occurrence of a defined function with parameters, which holds their current values.</summary>
internal sealed record ParameterizedFunctionNode : ExpressionNode
{
    private readonly ValueArray<ExpressionNode> children;

    internal ParameterizedFunctionNode(Symbol symbol, ImmutableArray<ExpressionNode> children, ValueArray<double> localValues)
        : base(symbol, children)
    {
        this.children = children;
        LocalValues = localValues;
    }

    /// <summary>Gets the values in the order of <see cref="FunctionSymbol.LocalParameters"/>.</summary>
    internal ValueArray<double> LocalValues { get; }

    public override ExpressionNode GetChild(int index) => children.GetChild(index);

    internal override ExpressionNode WithChild(int index, ExpressionNode replacement) =>
        children.TryReplaceChild(index, replacement, out var changed) ? new ParameterizedFunctionNode(Symbol, changed, LocalValues) : this;

    internal override ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children) =>
        this.children.TryReplaceChildren(children, out var changed) ? new ParameterizedFunctionNode(Symbol, changed, LocalValues) : this;

    internal ExpressionNode WithLocalValues(ValueArray<double> localValues) => new ParameterizedFunctionNode(Symbol, children.AsImmutableArray(), localValues);

    public bool Equals(ParameterizedFunctionNode? other) =>
        base.Equals(other) && children.Equals(other.children) && LocalValues.SequenceEqual(other.LocalValues, ExactValueComparer<double>.Instance);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(base.GetHashCode());
        hash.Add(children);
        foreach (var value in LocalValues)
            hash.Add(value, ExactValueComparer<double>.Instance);

        return hash.ToHashCode();
    }
}

internal static class ChildArrayExtensions
{
    extension(ValueArray<ExpressionNode> children)
    {
        internal ExpressionNode GetChild(int index)
        {
            if (index < 0 || index >= children.Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            return children[index];
        }

        internal bool TryReplaceChild(int index, ExpressionNode replacement, out ImmutableArray<ExpressionNode> changed)
        {
            changed = children.AsImmutableArray();
            if (children.GetChild(index).Equals(replacement))
                return false;

            changed = changed.SetItem(index, replacement);
            return true;
        }

        internal bool TryReplaceChildren(ReadOnlySpan<ExpressionNode> replacements, out ImmutableArray<ExpressionNode> changed)
        {
            changed = children.AsImmutableArray();
            for (var i = 0; i < replacements.Length; i++)
            {
                if (ReferenceEquals(children[i], replacements[i]))
                    continue;

                changed = [.. replacements];
                return true;
            }

            return false;
        }
    }
}
