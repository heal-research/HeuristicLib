using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Declares an operation that computes its result from its children alone.</summary>
/// <remarks>
/// The built-in operations are the static properties of <see cref="Symbols"/>, and <c>Symbols.Define</c> composes new
/// ones. Built-in operations compare by what they compute, so a defined function never equals one of them, not even
/// under the same name. Two defined functions are equal if their names and formulas are.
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
        return CreateNode(children, LocalParameters.IsEmpty ? [] : CreateLocalValues(random: null));
    }

    public sealed override ExpressionNode CreateNode(IRandomNumberGenerator random, params ImmutableArray<ExpressionNode> children)
    {
        ThrowIfWrongChildCount(children);
        return CreateNode(children, LocalParameters.IsEmpty ? [] : CreateLocalValues(random));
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

    internal ValueArray<double> CreateLocalValues(IRandomNumberGenerator? random) =>
        LocalParameters.Select(parameter => parameter.CreateValue(random)).ToValueArray();
}

/// <summary>A parameter inside a defined function.</summary>
/// <param name="Declaration">The rules for the value.</param>
/// <param name="Start">The start the formula gives, or <see langword="null"/> to initialize as declared.</param>
/// <param name="IsNested">Whether the parameter belongs to a function the formula calls, so its name is not visible outside.</param>
internal readonly record struct LocalParameter(IParameterSymbol Declaration, double? Start, bool IsNested)
{
    internal double CreateValue(IRandomNumberGenerator? random) => Start ?? Declaration.CreateInitialNumber(random);

    public bool Equals(LocalParameter other) =>
        IsNested == other.IsNested && ExactValueComparer<double?>.Instance.Equals(Start, other.Start) && Equals(Declaration, other.Declaration);

    public override int GetHashCode() => HashCode.Combine(Declaration, ExactValueComparer<double?>.Instance.GetHashCode(Start), IsNested);
}

/// <summary>Identifies what a built-in function computes, independently of its name and its evaluation.</summary>
internal enum BuiltInFunction
{
    Addition,
    Subtraction,
    Multiplication,
    Division,
    Negation,
    Exponential,
    Sine,
    Cosine,
    Tangent,
    HyperbolicTangent,
    Logarithm,
    SquareRoot,
    Absolute,
    Square,
    Cube,
    CubeRoot,
    Power,
    Root,
    AnalyticQuotient,
    Sigmoid
}

internal record BuiltInFunctionSymbol : FunctionSymbol
{
    private readonly Operation operation;

    internal BuiltInFunctionSymbol(BuiltInFunction function, string name, Operation operation)
        : this(function, name, OperationCatalog.GetInfo(operation).Arity)
    {
        this.operation = operation;
    }

    private protected BuiltInFunctionSymbol(BuiltInFunction function, string name, int arity)
        : base(name, arity)
    {
        Function = function;
    }

    internal BuiltInFunction Function { get; }

    /// <summary>Returns whether a call of <paramref name="name"/> in text means a built-in function, which ignores case.</summary>
    internal static bool IsBuiltInName(string name) => Symbols.ExtendedOperations.Any(function => string.Equals(function.Name, name, StringComparison.OrdinalIgnoreCase));

    public virtual bool Equals(BuiltInFunctionSymbol? other) => other is not null && Function == other.Function;

    public override int GetHashCode() => HashCode.Combine(typeof(BuiltInFunctionSymbol), Function);

    internal override void EmitNode(ExpressionNode node, ISymbolEmitter emitter)
    {
        for (var i = 0; i < Arity; i++)
            emitter.EmitChild(i);

        emitter.EmitOperation(operation);
    }
}

internal sealed record SigmoidSymbol() : BuiltInFunctionSymbol(BuiltInFunction.Sigmoid, "sigmoid", arity: 1)
{
    internal override void EmitNode(ExpressionNode node, ISymbolEmitter emitter)
    {
        emitter.EmitConstant(1.0);
        emitter.EmitConstant(1.0);
        emitter.EmitChild(0);
        emitter.EmitOperation(Operation.Negate);
        emitter.EmitOperation(Operation.Exp);
        emitter.EmitOperation(Operation.Add);
        emitter.EmitOperation(Operation.Divide);
    }
}

/// <summary>A function composed of other symbols.</summary>
internal sealed record DefinedFunctionSymbol : FunctionSymbol
{
    internal DefinedFunctionSymbol(string name, int arity, ExpressionNode body, ValueArray<LocalParameter> localParameters)
        : base(name, arity)
    {
        Body = body;
        LocalParameters = localParameters;
    }

    /// <summary>Gets the formula, in which arguments and parameters are references to be resolved at each occurrence.</summary>
    internal ExpressionNode Body { get; }

    /// <summary>
    /// Gets the parameters in the order of their first use. Those of a called function follow each other in its own order.
    /// </summary>
    internal override ValueArray<LocalParameter> LocalParameters { get; }

    public bool Equals(DefinedFunctionSymbol? other)
    {
        return ReferenceEquals(this, other)
            || (other is not null && Arity == other.Arity && string.Equals(Name, other.Name, StringComparison.Ordinal) && LocalParameters.Equals(other.LocalParameters) && Body.Equals(other.Body));
    }

    public override int GetHashCode() => HashCode.Combine(Name, Arity, Body.Length);

    public override bool SupportsLocalPerturbation => !LocalParameters.IsEmpty;

    internal override bool TryPerturb(ExpressionNode node, IRandomNumberGenerator random, out ExpressionNode perturbed)
    {
        perturbed = node;
        if (node is not ParameterizedFunctionNode occurrence)
            return false;

        var values = occurrence.LocalValues.ToArray();
        var hasChanged = false;
        for (var slot = 0; slot < values.Length; slot++)
            hasChanged |= LocalParameters[slot].Declaration.TryPerturbNumber(values[slot], random, out values[slot]);

        if (hasChanged)
            perturbed = occurrence.WithLocalValues(ValueArray.FromOwnedArray(values));
        return hasChanged;
    }

    internal override void EmitNode(ExpressionNode node, ISymbolEmitter emitter)
    {
        switch (node)
        {
            case ParameterizedFunctionNode occurrence:
                emitter.EmitBody(Body, occurrence.LocalValues);
                break;
            case NestedFunctionNode nested:
                emitter.EmitNestedBody(Body, nested.FirstSlot);
                break;
            default:
                emitter.EmitBody(Body, []);
                break;
        }
    }
}

/// <summary>Stands for an argument within the formula of a defined function.</summary>
internal sealed record ArgumentSymbol : Symbol
{
    private ArgumentSymbol()
        : base("argument", arity: 0)
    {
    }

    internal static ArgumentSymbol Instance { get; } = new();

    public override ExpressionNode CreateNode(IRandomNumberGenerator random, params ImmutableArray<ExpressionNode> children) =>
        throw new NotSupportedException("An argument exists only within the formula of a defined function.");

    internal override void EmitNode(ExpressionNode node, ISymbolEmitter emitter) => emitter.EmitArgument(((ArgumentNode)node).Index);
}
