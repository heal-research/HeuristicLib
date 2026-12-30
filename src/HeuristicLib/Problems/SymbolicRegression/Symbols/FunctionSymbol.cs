namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Declares an operation that computes its result from its children alone.</summary>
/// <remarks>
/// The static properties of <see cref="Symbols"/> are ready to use, and <c>Symbols.Define</c> composes new functions. Two
/// defined functions are equal if their names and formulas are. A defined function never equals one that the library
/// computes with instructions of its own, not even under the same name.
/// </remarks>
public abstract record FunctionSymbol : Symbol
{
    private protected FunctionSymbol(string name, int arity)
        : base(name, arity)
    {
    }

    /// <summary>Gets the parameters of which every occurrence holds its own values.</summary>
    internal virtual ValueArray<LocalParameter> LocalParameters => [];

    /// <summary>Applies the function to <paramref name="inputs"/>, in the order of its children.</summary>
    public ExpressionDraft Call(params ReadOnlySpan<ExpressionDraft> inputs) => ExpressionDraft.Apply(this, inputs);

    /// <summary>
    /// Creates an occurrence with the given children. Parameters inside the function start at the values its formula
    /// gives them.
    /// </summary>
    /// <exception cref="InvalidOperationException">A parameter inside the function has only a random start.</exception>
    public ExpressionNode CreateNode(params ImmutableArray<ExpressionNode> children)
    {
        ThrowIfWrongChildCount(children);
        return CreateNode(children, CreateLocalValues(random: null));
    }

    public sealed override ExpressionNode CreateNode(IRandomNumberGenerator random, params ImmutableArray<ExpressionNode> children)
    {
        ThrowIfWrongChildCount(children);
        return CreateNode(children, CreateLocalValues(random));
    }

    internal ExpressionNode CreateNode(ImmutableArray<ExpressionNode> children, ValueArray<double> localValues)
    {
        if (!localValues.IsEmpty)
            return new ParameterizedFunctionNode(this, children, localValues);

        return children.Length switch
        {
            1 => new UnaryFunctionNode(this, children[0]),
            2 => new BinaryFunctionNode(this, children[0], children[1]),
            _ => new NaryFunctionNode(this, children)
        };
    }

    internal ValueArray<double> CreateLocalValues(IRandomNumberGenerator? random)
    {
        if (LocalParameters.IsEmpty)
            return [];

        // A lambda that uses the generator would allocate for every created function node, even without parameters.
        var values = new double[LocalParameters.Count];
        for (var slot = 0; slot < values.Length; slot++)
            values[slot] = LocalParameters[slot].CreateValue(random);

        return ValueArray.FromOwnedArray(values);
    }
}
