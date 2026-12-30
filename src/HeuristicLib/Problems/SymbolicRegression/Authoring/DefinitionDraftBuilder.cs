namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>
/// Builds the formula of a function made by <c>Symbols.Define</c>. Its arguments and parameters are references, because
/// each occurrence of the function supplies its own inputs and values.
/// </summary>
internal sealed class DefinitionDraftBuilder : DraftBuilder
{
    private readonly List<LocalParameter> localParameters = [];

    private DefinitionDraftBuilder()
    {
    }

    internal static FunctionSymbol Define(string name, int arity, Func<IReadOnlyList<ExpressionDraft>, ExpressionDraft> definition)
    {
        var builder = new DefinitionDraftBuilder();
        var arguments = Enumerable.Range(0, arity).Select<int, ExpressionDraft>(index => new ArgumentDraft(builder, index)).ToValueArray();
        var draft = definition(arguments);
        try
        {
            var body = draft.BuildNode(builder);
            return new DefinedFunctionSymbol(name, arity, body, builder.localParameters.ToValueArray());
        }
        catch (InvalidOperationException exception)
        {
            throw new ArgumentException($"The definition of '{name}' is not valid. {exception.Message}", nameof(definition), exception);
        }
    }

    internal override ExpressionNode BuildVariable(VariableDraft draft) => throw CreateVariableException(draft.Name);

    internal override ExpressionNode BuildConstant(ConstantDraft draft) => new TerminalNode(draft.Symbol);

    protected override ExpressionNode BuildNewParameter(ParameterDraft draft)
    {
        localParameters.Add(new LocalParameter(draft.Symbol, draft.Start, IsNested: false));
        return new LocalParameterNode(draft.Symbol, slot: localParameters.Count - 1);
    }

    internal override ExpressionNode BuildFunction(FunctionDraft draft)
    {
        var symbol = draft.Symbol;
        if (symbol.LocalParameters.IsEmpty)
            return symbol.CreateNode(BuildInputs(draft.Inputs), localValues: []);

        // The parameters of the called function come before those of its inputs, as in the order of an expression.
        var firstSlot = localParameters.Count;
        localParameters.AddRange(symbol.LocalParameters.Select(parameter => parameter with { IsNested = true }));
        return new NestedFunctionNode(symbol, BuildInputs(draft.Inputs), firstSlot);
    }

    internal override ExpressionNode BuildValue<TNodeValue>(ValueDraft<TNodeValue> draft)
    {
        if (draft.Symbol is VariableSymbol)
            throw CreateVariableException($"{draft.Value}");

        return draft.Symbol.CreateNode(draft.Value, BuildInputs(draft.Inputs));
    }

    internal override ExpressionNode BuildArgument(ArgumentDraft draft)
    {
        if (!ReferenceEquals(draft.Definition, this))
            throw new InvalidOperationException("The formula uses an argument of another definition.");

        return new TerminalNode(new ArgumentSymbol(draft.Index));
    }

    private static InvalidOperationException CreateVariableException(string name)
    {
        return new($"It reads the variable '{name}'. Pass the variable as an argument instead.");
    }
}
