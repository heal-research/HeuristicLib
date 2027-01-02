namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>
/// Builds the formula of a function made by <c>Symbols.Define</c>. Its arguments and parameters are references, because
/// each occurrence of the function supplies its own inputs and values. Shared parameters refer to values of the expression.
/// </summary>
internal sealed class DefinitionDraftBuilder : DraftBuilder
{
    private readonly string functionName;
    private readonly bool sharesParameters;
    private readonly List<LocalParameter> localParameters = [];

    private DefinitionDraftBuilder(string functionName, bool sharesParameters)
    {
        this.functionName = functionName;
        this.sharesParameters = sharesParameters;
    }

    internal static FunctionSymbol Define(string name, int arity, bool sharesParameters, Func<IReadOnlyList<ExpressionDraft>, ExpressionDraft> definition)
    {
        var builder = new DefinitionDraftBuilder(name, sharesParameters);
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

    internal override ExpressionNode BuildVariable(VariableDraft draft)
    {
        throw new InvalidOperationException($"It reads the variable '{draft.Name}'. Pass the variable as an argument instead.");
    }

    internal override ExpressionNode BuildConstant(ConstantDraft draft) => new TerminalNode(draft.Symbol);

    protected override ExpressionNode BuildNewParameter(ParameterDraft draft)
    {
        if (!sharesParameters)
        {
            localParameters.Add(new LocalParameter(draft.Symbol, draft.Start, IsNested: false));
            return new LocalParameterNode(draft.Symbol, slot: localParameters.Count - 1);
        }

        if (draft.Symbol.ParameterName is not string name)
            throw new InvalidOperationException("A parameter without a name cannot be shared. Name it.");

        // The expression knows the parameter by a name that no other function uses, and with the start as its declaration.
        var declaration = draft.Symbol.Rename($"{functionName}[{name}]", draft.Start);
        localParameters.Add(new LocalParameter(declaration, Start: null, IsNested: false));
        return new TerminalNode(declaration);
    }

    internal override ExpressionNode BuildFunction(FunctionDraft draft)
    {
        var symbol = draft.Symbol;
        if (symbol.LocalParameters.IsEmpty)
            return symbol.CreateNode(BuildInputs(draft.Inputs), localValues: []);

        CheckCall(symbol);

        // The parameters of the called function come before those of its inputs, as in the order of an expression.
        var firstSlot = localParameters.Count;
        localParameters.AddRange(symbol.LocalParameters.Select(parameter => parameter with { IsNested = true }));
        return new NestedFunctionNode(symbol, BuildInputs(draft.Inputs), firstSlot);
    }

    // On its own, because a deep formula must not need more stack for messages.
    private void CheckCall(FunctionSymbol symbol)
    {
        if (!symbol.SharedDeclarations.IsEmpty)
            throw new InvalidOperationException($"It calls '{symbol.Name}', whose parameters all of its occurrences share. Pass its value as an argument instead.");
        if (sharesParameters)
            throw new InvalidOperationException($"It shares its parameters, but calls '{symbol.Name}', which has its own. Write out the formula of '{symbol.Name}' instead.");
    }

    internal override ExpressionNode BuildValue<TNodeValue>(ValueDraft<TNodeValue> draft)
    {
        return draft.Symbol.CreateNode(draft.Value, BuildInputs(draft.Inputs));
    }

    internal override ExpressionNode BuildArgument(ArgumentDraft draft)
    {
        if (!ReferenceEquals(draft.Definition, this))
            throw new InvalidOperationException("The formula uses an argument of another definition.");

        return new TerminalNode(new ArgumentSymbol(draft.Index));
    }
}
