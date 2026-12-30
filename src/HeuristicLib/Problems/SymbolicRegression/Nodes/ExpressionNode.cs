using System.Globalization;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Represents an immutable node in an <see cref="ExpressionTree"/>.</summary>
/// <remarks>
/// Nodes expose expression structure for inspection and may be shared by multiple occurrences.
/// Apply edits through <see cref="ExpressionTree"/> using an <see cref="ExpressionPoint"/>.
/// </remarks>
public abstract record ExpressionNode
{
    // Marks a node whose subtree refers to a value of the surrounding expression. It shares its field with the depth, so
    // that ordinary nodes do not pay for it.
    private const int SharedParameterFlag = int.MinValue;

    private readonly int depthAndFlag;

    private protected ExpressionNode(Symbol symbol, bool isSharedParameter = false)
    {
        Symbol = symbol;
        Length = 1;
        depthAndFlag = isSharedParameter ? SharedParameterFlag | 1 : 1;
    }

    private protected ExpressionNode(Symbol symbol, ExpressionNode child)
    {
        Symbol = symbol;
        Length = child.Length + 1;
        depthAndFlag = child.depthAndFlag + 1;
    }

    private protected ExpressionNode(Symbol symbol, ExpressionNode left, ExpressionNode right)
    {
        Symbol = symbol;
        Length = left.Length + right.Length + 1;
        depthAndFlag = (Math.Max(left.Depth, right.Depth) + 1) | ((left.depthAndFlag | right.depthAndFlag) & SharedParameterFlag);
    }

    private protected ExpressionNode(Symbol symbol, ImmutableArray<ExpressionNode> children)
    {
        Symbol = symbol;
        Length = 1;
        var depth = 0;
        var flag = 0;
        foreach (var child in children)
        {
            Length += child.Length;
            depth = Math.Max(depth, child.Depth);
            flag |= child.depthAndFlag & SharedParameterFlag;
        }

        depthAndFlag = (depth + 1) | flag;
    }

    public int Length { get; }

    public int Depth => depthAndFlag & ~SharedParameterFlag;

    public Symbol Symbol { get; }

    public int Arity => Symbol.Arity;

    public string Name => Symbol.Name;

    /// <summary>Gets whether the node or a descendant is an occurrence of a named parameter of the expression.</summary>
    internal bool HasSharedParameters => depthAndFlag < 0;

    /// <summary>Gets the text of the value an <see cref="ExpressionNode{TNodeValue}"/> stores. It is empty for any other node.</summary>
    internal virtual string ValueText => "";

    /// <summary>Returns the child at <paramref name="index"/>.</summary>
    /// <param name="index">A child index in the range <c>[0, Arity)</c>.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is outside the range <c>[0, Arity)</c>.
    /// </exception>
    public abstract ExpressionNode GetChild(int index);

    /// <summary>Returns a copy of the node with another child. It does not compare the children, which could be large.</summary>
    internal abstract ExpressionNode WithChild(int index, ExpressionNode replacement);

    /// <summary>Returns the node with all its children replaced, or this node if none of them is another object.</summary>
    internal abstract ExpressionNode WithChildren(ReadOnlySpan<ExpressionNode> children);

    public IEnumerable<ExpressionNode> TraversePreOrder()
    {
        yield return this;
        for (var i = 0; i < Arity; i++)
        {
            var child = GetChild(i);
            foreach (var descendant in child.TraversePreOrder())
                yield return descendant;
        }
    }

    public IEnumerable<ExpressionNode> TraversePostOrder()
    {
        for (var i = 0; i < Arity; i++)
        {
            var child = GetChild(i);
            foreach (var descendant in child.TraversePostOrder())
                yield return descendant;
        }

        yield return this;
    }

    public IEnumerable<ExpressionNode> TraverseBreadthFirst()
    {
        var pending = new Queue<ExpressionNode>();
        pending.Enqueue(this);
        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            yield return current;

            for (var i = 0; i < current.Arity; i++)
                pending.Enqueue(current.GetChild(i));
        }
    }
}

/// <summary>Represents an occurrence that stores a value of its own.</summary>
/// <typeparam name="TNodeValue">The type of the stored value, which may differ from the type of the computed result.</typeparam>
public abstract record ExpressionNode<TNodeValue> : ExpressionNode
    where TNodeValue : IEquatable<TNodeValue>
{
    private protected ExpressionNode(Symbol symbol, TNodeValue value)
        : base(symbol)
    {
        Value = value;
    }

    private protected ExpressionNode(Symbol symbol, TNodeValue value, ImmutableArray<ExpressionNode> children)
        : base(symbol, children)
    {
        Value = value;
    }

    /// <summary>Gets the stored value, such as the name of a variable or the current value of an unnamed parameter.</summary>
    public TNodeValue Value { get; }

    internal sealed override string ValueText => Convert.ToString(Value, CultureInfo.InvariantCulture) ?? "";

    internal abstract ExpressionNode WithValue(TNodeValue value);

    public virtual bool Equals(ExpressionNode<TNodeValue>? other) => base.Equals(other) && ExactValueComparer<TNodeValue>.Instance.Equals(Value, other.Value);

    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), ExactValueComparer<TNodeValue>.Instance.GetHashCode(Value));
}
