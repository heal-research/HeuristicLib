using System.Diagnostics.CodeAnalysis;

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

    /// <summary>Gets the named parameters that an occurrence refers to. The expression holds their values.</summary>
    internal virtual ValueArray<ParameterSymbol> SharedDeclarations => [];

    /// <summary>
    /// Gets the name of the first of these parameters, or <see langword="null"/> if there are none. It stands for all of them,
    /// because a name belongs to only one symbol of an expression.
    /// </summary>
    internal string? FirstSharedName => SharedDeclarations is [var first, ..] ? first.ParameterName : null;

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

    /// <summary>Changes the data of an occurrence for a place whose types are known.</summary>
    internal virtual bool TryPerturb(
        ExpressionNode node, IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out ExpressionNode perturbed)
    {
        return TryPerturb(node, random, out perturbed);
    }

    /// <summary>Creates an occurrence with random data for a place whose types are known.</summary>
    internal virtual bool TryCreateNode(
        IRandomNumberGenerator random, ImmutableArray<ExpressionNode> children, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result,
        [NotNullWhen(true)] out ExpressionNode? node)
    {
        node = CreateNode(random, children);
        return true;
    }

    /// <summary>
    /// Returns whether a formula can exchange the occurrences of both symbols. That of an unnamed parameter depends on the
    /// number type and the bounds, and not on how a search chooses or changes the value.
    /// </summary>
    internal virtual bool IsSameDeclaration(Symbol other) => Equals(other);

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

    /// <summary>
    /// Draws the value of a new occurrence that fits to its inputs and its place. The default is <see cref="CreateValue"/>.
    /// </summary>
    /// <param name="random">Draws the value.</param>
    /// <param name="inputs">The types of the children. The children themselves do not exist yet.</param>
    /// <param name="result">The type that the place needs, or <see langword="null"/> if several fit.</param>
    /// <param name="value">The value.</param>
    /// <returns>Whether there is such a value.</returns>
    /// <remarks>
    /// Override it if the value decides which inputs fit or which type the result has. A search in a space with such types
    /// calls it with a random number generator of its own to learn which types the symbol can return, and checks every value
    /// that it draws. A value that does not fit is only a lost attempt.
    /// </remarks>
    protected virtual bool TryCreateValue(
        IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out TNodeValue value)
    {
        value = CreateValue(random);
        return true;
    }

    /// <summary>Derives a changed value for an occurrence. The default never changes a value.</summary>
    /// <remarks>
    /// Override <see cref="Symbol.SupportsLocalPerturbation"/> as well. A result that is not valid leaves the occurrence as it is.
    /// </remarks>
    protected virtual bool TryPerturbValue(TNodeValue value, IRandomNumberGenerator random, out TNodeValue perturbed)
    {
        perturbed = value;
        return false;
    }

    /// <summary>
    /// Derives a changed value that fits to the inputs and the place of the occurrence. The default ignores the types.
    /// </summary>
    /// <param name="value">The current value.</param>
    /// <param name="random">Draws the change.</param>
    /// <param name="inputs">The types of the children.</param>
    /// <param name="result">The type that the place needs, or <see langword="null"/> if several fit.</param>
    /// <param name="perturbed">The changed value.</param>
    /// <returns>Whether there is another value. One that does not fit leaves the occurrence as it is.</returns>
    protected virtual bool TryPerturbValue(
        TNodeValue value, IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out TNodeValue perturbed)
    {
        return TryPerturbValue(value, random, out perturbed);
    }

    /// <summary>Describes the calculation of <paramref name="node"/> as a sequence that leaves exactly one value.</summary>
    /// <remarks>
    /// It may depend on the value of the node, but not on its children, because a search also calls it before they exist.
    /// </remarks>
    protected abstract void Emit(ExpressionNode<TNodeValue> node, IExpressionEmitter emitter);

    internal sealed override bool TryPerturb(ExpressionNode node, IRandomNumberGenerator random, out ExpressionNode perturbed)
    {
        var valueNode = (ExpressionNode<TNodeValue>)node;
        var isChanged = TryPerturbValue(valueNode.Value, random, out var value) && IsValidValue(value);
        perturbed = isChanged ? valueNode.WithValue(value) : node;
        return isChanged;
    }

    internal sealed override bool TryPerturb(
        ExpressionNode node, IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out ExpressionNode perturbed)
    {
        var valueNode = (ExpressionNode<TNodeValue>)node;
        var isChanged = TryPerturbValue(valueNode.Value, random, ExpressionType.WithoutColumns(inputs), result?.WithoutColumn(), out var value) && IsValidValue(value);
        perturbed = isChanged ? valueNode.WithValue(value) : node;
        return isChanged;
    }

    internal sealed override bool TryCreateNode(
        IRandomNumberGenerator random, ImmutableArray<ExpressionNode> children, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result,
        [NotNullWhen(true)] out ExpressionNode? node)
    {
        var isCreated = TryCreateValue(random, ExpressionType.WithoutColumns(inputs), result?.WithoutColumn(), out var value) && IsValidValue(value);
        node = isCreated ? CreateNode(value, children) : null;
        return isCreated;
    }

    internal sealed override void EmitNode(ExpressionNode node, IExpressionEmitter emitter) => Emit((ExpressionNode<TNodeValue>)node, emitter);
}
