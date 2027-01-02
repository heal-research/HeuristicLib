namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Declares an operation that computes its result from its children alone.</summary>
/// <remarks>
/// <para>
/// The static properties of <see cref="Symbols"/> are ready to use, and <c>Symbols.Define</c> composes new functions. Two
/// defined functions are equal if their names and formulas are.
/// </para>
/// <para>
/// Derive from this type to write the instructions yourself or to choose the complexity score. Two such functions are
/// equal if they have the same type, name and settings. Functions of different types always differ, also under one name.
/// </para>
/// </remarks>
public abstract record FunctionSymbol : Symbol
{
    /// <param name="name">The name shown in text. It does not have to differ from the name of another function.</param>
    /// <param name="arity">The number of children of every occurrence.</param>
    protected FunctionSymbol(string name, int arity)
        : base(name, arity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegative(arity);
    }

    /// <summary>
    /// Gets the parameters inside the function. Every occurrence holds its own values, unless <see cref="Symbol.SharedDeclarations"/>
    /// lists them.
    /// </summary>
    internal virtual ValueArray<LocalParameter> LocalParameters => [];

    /// <summary>
    /// Gets whether code cannot call the function by its name, so that it has to contain the calculation. This is known without a
    /// look at the functions that it calls.
    /// </summary>
    internal virtual bool IsWrittenOut => false;

    /// <summary>Applies the function to <paramref name="inputs"/>, in the order of its children.</summary>
    public ExpressionDraft Call(params ReadOnlySpan<ExpressionDraft> inputs) => ExpressionDraft.Apply(this, inputs);

    /// <summary>
    /// Returns the score of an occurrence for <see cref="ExpressionComplexityMetric"/>. The default is 1 plus the scores of
    /// the inputs.
    /// </summary>
    /// <param name="inputs">One entry for each child, in the order of the children.</param>
    public virtual double ScoreComplexity(ReadOnlySpan<ComplexityInput> inputs)
    {
        var score = 1.0;
        foreach (var input in inputs)
            score += input.Score;

        return score;
    }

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

    /// <summary>Describes the calculation as a sequence that leaves exactly one value.</summary>
    /// <remarks>It may run several times for one expression, so it must always describe the same calculation.</remarks>
    protected abstract void Emit(IExpressionEmitter emitter);

    internal sealed override void EmitNode(ExpressionNode node, IExpressionEmitter emitter) => Emit(emitter);

    internal ExpressionNode CreateNode(ImmutableArray<ExpressionNode> children, ValueArray<double> localValues)
    {
        if (!localValues.IsEmpty)
            return new ParameterizedFunctionNode(this, children, localValues);

        return children.Length switch
        {
            _ when !SharedDeclarations.IsEmpty => new NaryFunctionNode(this, children),
            1 => new UnaryFunctionNode(this, children[0]),
            2 => new BinaryFunctionNode(this, children[0], children[1]),
            _ => new NaryFunctionNode(this, children)
        };
    }

    internal ValueArray<double> CreateLocalValues(IRandomNumberGenerator? random, bool isQuestion = false)
    {
        if (LocalParameters.IsEmpty || !SharedDeclarations.IsEmpty)
            return [];

        // A lambda that uses the generator would allocate for every created function node, even without parameters.
        var values = new double[LocalParameters.Count];
        for (var slot = 0; slot < values.Length; slot++)
            values[slot] = isQuestion ? LocalParameters[slot].Placeholder : LocalParameters[slot].CreateValue(random);

        return ValueArray.FromOwnedArray(values);
    }
}
