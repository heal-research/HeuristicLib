namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>A function composed of other symbols.</summary>
internal sealed record DefinedFunctionSymbol : FunctionSymbol
{
    internal DefinedFunctionSymbol(string name, int arity, ExpressionNode body, ValueArray<LocalParameter> localParameters)
        : base(name, arity)
    {
        Body = body;
        LocalParameters = localParameters;
        SharedDeclarations = body.HasSharedParameters ? localParameters.Select(parameter => parameter.Declaration).ToValueArray() : [];
        IsWrittenOut = body.ListPreOrder().Any(node => node.Symbol is FunctionSymbol { IsWrittenOut: true });
    }

    /// <summary>
    /// Gets the formula, in which arguments and parameters are references to be resolved at each occurrence. A shared
    /// parameter is a reference to a value of the expression.
    /// </summary>
    internal ExpressionNode Body { get; }

    /// <summary>
    /// Gets the parameters in the order of their first use. Those of a called function follow each other in its own order.
    /// </summary>
    internal override ValueArray<LocalParameter> LocalParameters { get; }

    internal override ValueArray<ParameterSymbol> SharedDeclarations { get; }

    internal override bool IsWrittenOut { get; }

    public bool Equals(DefinedFunctionSymbol? other)
    {
        return ReferenceEquals(this, other)
            || (other is not null
                && Arity == other.Arity
                && string.Equals(Name, other.Name, StringComparison.Ordinal)
                && LocalParameters.Equals(other.LocalParameters)
                && Body.Equals(other.Body));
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
        {
            if (!LocalParameters[slot].Declaration.TryPerturbNumber(values[slot], random, out var changed))
                continue;

            values[slot] = changed;
            hasChanged = true;
        }

        if (hasChanged)
            perturbed = occurrence.WithLocalValues(ValueArray.FromOwnedArray(values));
        return hasChanged;
    }

    protected override void Emit(IExpressionEmitter emitter) => emitter.EmitBody(Body);
}

/// <summary>A parameter inside a defined function.</summary>
/// <param name="Declaration">The rules for the value.</param>
/// <param name="Start">The start the formula gives, or <see langword="null"/> to initialize as declared.</param>
/// <param name="IsNested">Whether the parameter belongs to a function that the formula calls, which hides its name outside.</param>
internal readonly record struct LocalParameter(ParameterSymbol Declaration, double? Start, bool IsNested)
{
    internal bool HasFixedStart => Start is not null || Declaration.HasFixedStart;

    internal double Placeholder => Start ?? Declaration.Placeholder;

    internal double CreateValue(IRandomNumberGenerator? random) => Start ?? Declaration.CreateInitialNumber(random);

    public bool Equals(LocalParameter other)
    {
        return IsNested == other.IsNested
            && ExactValueComparer<double?>.Instance.Equals(Start, other.Start)
            && Equals(Declaration, other.Declaration);
    }

    public override int GetHashCode() => HashCode.Combine(Declaration, ExactValueComparer<double?>.Instance.GetHashCode(Start), IsNested);
}

/// <summary>Stands for an argument within the formula of a defined function.</summary>
/// <param name="Index">The position of the argument.</param>
internal sealed record ArgumentSymbol(int Index) : Symbol("argument", arity: 0)
{
    public override ExpressionNode CreateNode(IRandomNumberGenerator random, params ImmutableArray<ExpressionNode> children)
    {
        throw new NotSupportedException("An argument exists only within the formula of a defined function.");
    }

    internal override void EmitNode(ExpressionNode node, IExpressionEmitter emitter) => emitter.EmitArgument(Index);
}
