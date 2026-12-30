namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Declares a terminal that reads one of several input columns and stores its name.</summary>
/// <remarks>
/// <see cref="SelectionWeights"/> is the only member a <c>with</c> expression may set, so
/// <c>symbol with { SelectionWeights = … }</c> reweights the unchanged variables; sampling a different set of variables
/// means constructing a new symbol. A symbol is compared by value, so a reweighted symbol no longer matches the nodes
/// an earlier one created, which makes reweighting a configuration-time facility rather than a way to retune a running
/// algorithm.
/// </remarks>
public sealed record VariableSymbol : Symbol<string>
{
    public VariableSymbol(IReadOnlyList<string> variables, IReadOnlyList<double>? selectionWeights = null)
        : base("variable", arity: 0)
    {
        var items = variables.ToValueArray();
        if (items.IsEmpty)
            throw new ArgumentException("At least one variable must be supplied.", nameof(variables));

        if (items.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Variable names must not be empty.", nameof(variables));

        sampler = new WeightedItemSampler<string>(items, selectionWeights);
    }

    private readonly WeightedItemSampler<string> sampler;

    public ValueArray<string> Variables => sampler.Items;

    /// <summary>
    /// Gets the configured selection weights, exactly as supplied, or an empty collection for uniform selection.
    /// Setting them reweights <see cref="Variables"/>; an empty collection restores uniform selection.
    /// </summary>
    public ValueArray<double> SelectionWeights
    {
        get => sampler.Weights;
        init => sampler = sampler with { Weights = value };
    }

    public override bool SupportsLocalPerturbation => true;

    protected override bool AllowsValue(string value) => Variables.Contains(value, StringComparer.Ordinal);

    protected override string CreateValue(IRandomNumberGenerator random) => sampler.Sample(random);

    protected override bool TryPerturbValue(string value, IRandomNumberGenerator random, out string perturbed)
    {
        perturbed = sampler.Sample(random);
        return true;
    }

    protected override void Emit(ExpressionNode<string> node, IExpressionEmitter emitter) => emitter.EmitVariable(node.Value);
}
