using System.Globalization;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Turns a draft into nodes, either for an expression or for the formula of a defined function.</summary>
/// <remarks>
/// The uses of each parameter name are compared before any node is created, so the result does not depend on their order.
/// </remarks>
internal sealed class ExpressionBinder
{
    private readonly IReadOnlyList<Symbol>? symbols;
    private readonly IRandomNumberGenerator? random;
    private readonly object? definitionOwner;
    private readonly Dictionary<string, NamedParameter> namedParameters;
    private readonly List<LocalParameter>? localParameters;
    private readonly Dictionary<string, int> slotByName = new(StringComparer.Ordinal);

    private ExpressionBinder(ExpressionDraft draft, IReadOnlyList<Symbol>? symbols, IRandomNumberGenerator? random, object? definitionOwner = null)
    {
        this.symbols = symbols;
        this.random = random;
        this.definitionOwner = definitionOwner;
        localParameters = definitionOwner is null ? null : [];
        namedParameters = CollectNamedParameters(draft);
    }

    internal static ExpressionTree Bind(ExpressionDraft draft, IReadOnlyList<Symbol>? symbols, IRandomNumberGenerator? random)
    {
        var binder = new ExpressionBinder(draft, symbols, random);
        var root = draft.BuildNode(binder);
        var bindings = ExpressionTree.GetSharedDeclarations(root)
            .Select(declaration => new SharedParameterBinding(declaration, binder.namedParameters[declaration.ParameterName!].Start ?? declaration.CreateInitialNumber(random)));

        return new ExpressionTree(root, [.. bindings]);
    }

    internal static FunctionSymbol Define(string name, int arity, Func<IReadOnlyList<ExpressionDraft>, ExpressionDraft> definition)
    {
        var owner = new object();
        var arguments = Enumerable.Range(0, arity).Select(index => new ArgumentDraft(owner, index)).ToValueArray();
        var draft = definition(arguments.Select(argument => (ExpressionDraft)argument).ToValueArray());
        try
        {
            var binder = new ExpressionBinder(draft, symbols: null, random: null, owner);
            var body = draft.BuildNode(binder);
            return new DefinedFunctionSymbol(name, arity, body, binder.localParameters!.ToValueArray());
        }
        catch (InvalidOperationException exception)
        {
            throw new ArgumentException($"The definition of '{name}' is not valid. {exception.Message}", nameof(definition), exception);
        }
    }

    internal ExpressionNode BuildVariable(VariableDraft draft)
    {
        ThrowIfDefining(draft.Name);
        var symbol = draft.Symbol is not null
            ? Resolve(draft.Symbol, $"variable '{draft.Name}'")
            : Resolve(new VariableSymbol([draft.Name]), candidate => candidate.Variables.Contains(draft.Name, StringComparer.Ordinal), $"variable '{draft.Name}'");
        return symbol.CreateNode(draft.Name);
    }

    internal ExpressionNode BuildValue<TNodeValue>(ValueDraft<TNodeValue> draft)
    {
        if (draft is ValueDraft<string> { Symbol: VariableSymbol } variable)
            ThrowIfDefining(variable.Value);

        return Resolve(draft.Symbol, draft.Symbol.Name).CreateNode(draft.Value, BuildChildren(draft.Inputs));
    }

    internal ExpressionNode BuildParameter(ParameterDraft draft)
    {
        if (draft.Symbol.ParameterName is string name)
        {
            var parameter = namedParameters[name];
            if (localParameters is null)
                return new TerminalNode((Symbol)parameter.Declaration);

            if (!slotByName.TryGetValue(name, out var sharedSlot))
            {
                sharedSlot = AddLocalParameter(parameter.Declaration, parameter.Start);
                slotByName.Add(name, sharedSlot);
            }

            return new LocalParameterNode((Symbol)parameter.Declaration, sharedSlot);
        }

        var declaration = ResolveParameter(draft);
        ThrowIfInvalidStart(declaration, draft.Start);
        return localParameters is not null
            ? new LocalParameterNode((Symbol)declaration, AddLocalParameter(declaration, draft.Start))
            : declaration.CreateNode(draft.Start ?? declaration.CreateInitialNumber(random));
    }

    internal ExpressionNode BuildFunction(FunctionDraft draft)
    {
        var symbol = Resolve(draft.Symbol, draft.Symbol.Name);
        if (symbol.LocalParameters.IsEmpty)
            return symbol.CreateNode(BuildChildren(draft.Inputs), localValues: []);

        if (localParameters is null)
        {
            var values = draft.LocalValues.IsEmpty ? symbol.CreateLocalValues(random) : draft.LocalValues;
            return symbol.CreateNode(BuildChildren(draft.Inputs), values);
        }

        // The parameters of the called function come before those of its inputs, as in the order of an expression.
        var firstSlot = localParameters.Count;
        localParameters.AddRange(symbol.LocalParameters.Select(parameter => parameter with { IsNested = true }));
        return new NestedFunctionNode(symbol, BuildChildren(draft.Inputs), firstSlot);
    }

    internal ExpressionNode BuildArgument(ArgumentDraft draft)
    {
        if (!ReferenceEquals(draft.Owner, definitionOwner))
            throw new InvalidOperationException("The formula uses an argument of another definition.");

        return new ArgumentNode(draft.Index);
    }

    private ImmutableArray<ExpressionNode> BuildChildren(ValueArray<ExpressionDraft> children) => [.. children.Select(child => child.BuildNode(this))];

    /// <summary>Returns the symbol to use for a declaration that is wanted exactly.</summary>
    internal TSymbol Resolve<TSymbol>(TSymbol symbol, string term)
        where TSymbol : Symbol =>
        Resolve(symbol, candidate => candidate.Equals(symbol), term);

    private TSymbol Resolve<TSymbol>(TSymbol localSymbol, Func<TSymbol, bool> matches, string term)
        where TSymbol : Symbol
    {
        if (symbols is null)
            return localSymbol;

        var matching = symbols.OfType<TSymbol>().Where(matches).ToArray();
        return matching.Length switch
        {
            1 => matching[0],
            0 => throw new InvalidOperationException($"Draft {term} does not match a symbol in the supplied search space."),
            _ => throw new InvalidOperationException($"Draft {term} matches multiple symbols in the supplied search space.")
        };
    }

    private IParameterSymbol ResolveParameter(ParameterDraft draft)
    {
        if (symbols is null)
            return draft.Symbol;

        var kind = draft.Symbol.IsInteger ? "integer parameter" : "parameter";
        var term = draft.Symbol.ParameterName is string name ? $"{kind} '{name}'" : kind;
        return (IParameterSymbol)Resolve((Symbol)draft.Symbol, candidate => candidate is IParameterSymbol parameter && IsWanted(parameter, draft), term);
    }

    private static bool IsWanted(IParameterSymbol candidate, ParameterDraft draft)
    {
        if (draft.IsExplicit)
            return candidate.Equals(draft.Symbol);

        return candidate.IsInteger == draft.Symbol.IsInteger
            && string.Equals(candidate.ParameterName, draft.Symbol.ParameterName, StringComparison.Ordinal)
            && (!draft.HasBounds || HasSameBounds(candidate, draft.Symbol));
    }

    private static bool HasSameBounds(IParameterSymbol left, IParameterSymbol right) => Nullable.Equals(left.Minimum, right.Minimum) && Nullable.Equals(left.Maximum, right.Maximum);

    private int AddLocalParameter(IParameterSymbol declaration, double? start)
    {
        localParameters!.Add(new LocalParameter(declaration, start, IsNested: false));
        return localParameters.Count - 1;
    }

    private Dictionary<string, NamedParameter> CollectNamedParameters(ExpressionDraft draft)
    {
        return EnumerateParameters(draft)
            .Where(parameter => parameter.Symbol.ParameterName is not null)
            .GroupBy(parameter => parameter.Symbol.ParameterName!, StringComparer.Ordinal)
            .ToDictionary(uses => uses.Key, uses => Combine(uses.Key, [.. uses]), StringComparer.Ordinal);
    }

    private static IEnumerable<ParameterDraft> EnumerateParameters(ExpressionDraft draft) =>
        draft is ParameterDraft parameter ? [parameter] : draft.Children.SelectMany(EnumerateParameters);

    // A use may leave the declaration or the start open. Everything the uses do state must agree.
    private NamedParameter Combine(string name, IReadOnlyList<ParameterDraft> uses)
    {
        var wanted = uses.FirstOrDefault(use => use.IsExplicit) ?? uses.FirstOrDefault(use => use.HasBounds) ?? uses[0];
        if (uses.FirstOrDefault(use => !IsWanted(wanted.Symbol, use)) is ParameterDraft conflict)
            throw new InvalidOperationException(wanted.Symbol.DescribeDifference(conflict.Symbol));

        var starts = uses.Where(use => use.Start is not null).Select(use => use.Start!.Value).Distinct(ExactValueComparer<double>.Instance).ToArray();
        if (starts.Length > 1)
            throw new InvalidOperationException($"The uses of the parameter '{name}' start at different values: {string.Join(" and ", starts.Select(start => start.ToString(CultureInfo.InvariantCulture)))}.");

        double? start = starts.Length == 1 ? starts[0] : null;
        var declaration = ResolveParameter(wanted);
        ThrowIfInvalidStart(declaration, start);
        return new NamedParameter(declaration, start);
    }

    private void ThrowIfDefining(string variableName)
    {
        if (localParameters is not null)
            throw new InvalidOperationException($"It reads the variable '{variableName}'. Pass the variable as an argument instead.");
    }

    private static void ThrowIfInvalidStart(IParameterSymbol declaration, double? start)
    {
        if (start is double value && !declaration.IsValidNumber(value))
            throw new InvalidOperationException($"{declaration.Description} cannot start at {value.ToString(CultureInfo.InvariantCulture)}. {declaration.ValidValues}");
    }

    private readonly record struct NamedParameter(IParameterSymbol Declaration, double? Start);
}
