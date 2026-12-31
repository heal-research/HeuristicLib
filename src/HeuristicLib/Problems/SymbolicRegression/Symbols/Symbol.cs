namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Declares what a node of an expression computes and how many children it has.</summary>
/// <remarks>
/// A symbol is an immutable value shared by all its occurrences. Data that differs between occurrences is stored on the
/// nodes, and the library creates every node. Derive from <see cref="FunctionSymbol"/> for a function of the children alone
/// and from <see cref="Symbol{TNodeValue}"/> for a symbol that stores data at every occurrence. <see cref="Symbols"/>
/// provides functions, constants and parameters.
/// </remarks>
public abstract record Symbol
{
    private protected Symbol(string name, int arity)
    {
        Name = name;
        Arity = arity;
    }

    public string Name { get; }

    /// <summary>Gets the number of children of every occurrence. Zero means that the symbol is a terminal.</summary>
    public int Arity { get; }

    /// <summary>Gets whether a mutation can change the data stored at an occurrence without replacing the symbol.</summary>
    public virtual bool SupportsLocalPerturbation => false;

    /// <summary>Creates an occurrence with the given children and randomly initialized data.</summary>
    /// <remarks>
    /// An occurrence of a named parameter only refers to a value of the surrounding expression. Turn the finished nodes
    /// into an expression with <see cref="ExpressionTree.FromNode(ExpressionNode, IRandomNumberGenerator, ExpressionTree?)"/>,
    /// which supplies that value.
    /// </remarks>
    public abstract ExpressionNode CreateNode(IRandomNumberGenerator random, params ImmutableArray<ExpressionNode> children);

    internal virtual bool TryPerturb(ExpressionNode node, IRandomNumberGenerator random, out ExpressionNode perturbed)
    {
        perturbed = node;
        return false;
    }

    internal abstract void EmitNode(ExpressionNode node, IExpressionEmitter emitter);

    private protected void ThrowIfWrongChildCount(ImmutableArray<ExpressionNode> children)
    {
        if (children.Length != Arity)
            throw new ArgumentException($"Symbol '{Name}' requires {Arity} children but received {children.Length}.", nameof(children));
    }
}

/// <summary>Declares a symbol that stores a typed value at each occurrence, such as the name of a variable.</summary>
/// <typeparam name="TNodeValue">
/// The type of the stored value, which takes part in the equality of expressions. It must be immutable and compare by
/// value. The compiler only rules out types without an <see cref="IEquatable{T}"/> of their own, such as arrays, lists and
/// enums. It accepts an <see cref="ImmutableArray{T}"/> or a record that holds an array, which compare by reference. Use a
/// <see cref="ValueArray{T}"/> for a collection and a small record around an enum. The result of evaluating the
/// occurrence may have another type.
/// </typeparam>
/// <remarks>Explicit, sampled and perturbed values all pass <see cref="IsValidValue"/>.</remarks>
public abstract record Symbol<TNodeValue> : Symbol
    where TNodeValue : IEquatable<TNodeValue>
{
    protected Symbol(string name, int arity)
        : base(name, arity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegative(arity);
    }

    public sealed override ExpressionNode CreateNode(IRandomNumberGenerator random, params ImmutableArray<ExpressionNode> children)
    {
        ThrowIfWrongChildCount(children);
        return CreateNode(CreateValue(random), children);
    }

    /// <summary>Creates an occurrence that stores <paramref name="value"/>.</summary>
    public ExpressionNode<TNodeValue> CreateNode(TNodeValue value, params ImmutableArray<ExpressionNode> children)
    {
        ThrowIfWrongChildCount(children);
        ThrowIfInvalidValue(value);
        return children.IsEmpty ? new TerminalValueNode<TNodeValue>(this, value) : new BranchValueNode<TNodeValue>(this, value, children);
    }

    /// <summary>Returns whether an occurrence of this symbol may store <paramref name="value"/>.</summary>
    public bool IsValidValue(TNodeValue value) => value is not null && AllowsValue(value);

    /// <summary>Throws unless <see cref="IsValidValue"/> accepts <paramref name="value"/>.</summary>
    public void ThrowIfInvalidValue(TNodeValue value)
    {
        if (!IsValidValue(value))
            throw new ArgumentException($"Symbol '{Name}' does not allow the value '{value}'.", nameof(value));
    }

    /// <summary>Restricts the values an occurrence may store. The default allows every value.</summary>
    protected virtual bool AllowsValue(TNodeValue value) => true;

    /// <summary>Draws the value of a new occurrence.</summary>
    protected abstract TNodeValue CreateValue(IRandomNumberGenerator random);

    /// <summary>Derives a changed value for an occurrence. The default never changes a value.</summary>
    /// <remarks>
    /// Override <see cref="Symbol.SupportsLocalPerturbation"/> as well. A result that is not valid leaves the occurrence as it is.
    /// </remarks>
    protected virtual bool TryPerturbValue(TNodeValue value, IRandomNumberGenerator random, out TNodeValue perturbed)
    {
        perturbed = value;
        return false;
    }

    /// <summary>Describes the calculation of <paramref name="node"/> as a sequence that leaves exactly one value.</summary>
    protected abstract void Emit(ExpressionNode<TNodeValue> node, IExpressionEmitter emitter);

    internal sealed override bool TryPerturb(ExpressionNode node, IRandomNumberGenerator random, out ExpressionNode perturbed)
    {
        var valueNode = (ExpressionNode<TNodeValue>)node;
        if (!TryPerturbValue(valueNode.Value, random, out var value) || !IsValidValue(value))
        {
            perturbed = node;
            return false;
        }

        perturbed = valueNode.WithValue(value);
        return true;
    }

    internal sealed override void EmitNode(ExpressionNode node, IExpressionEmitter emitter) => Emit((ExpressionNode<TNodeValue>)node, emitter);
}
