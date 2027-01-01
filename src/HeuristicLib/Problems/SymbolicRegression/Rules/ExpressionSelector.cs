namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Selects occurrences in a formula, for which it then creates rules.</summary>
/// <remarks>Get one from <see cref="ExpressionRule.AnyOf"/> and the other static members of <see cref="ExpressionRule"/>.</remarks>
public sealed record ExpressionSelector
{
    private readonly SelectorKind kind;
    private readonly ValueArray<Symbol> symbols = [];
    private readonly ValueArray<string> variableNames = [];

    internal ExpressionSelector(SelectorKind kind)
    {
        this.kind = kind;
    }

    internal static ExpressionSelector Create(IReadOnlyList<Symbol> symbols)
    {
        if (symbols.Count == 0)
            throw new ArgumentException("At least one symbol must be supplied.", nameof(symbols));

        var names = symbols.OfType<VariableSymbol>().SelectMany(symbol => symbol.Variables).Distinct(StringComparer.Ordinal);
        return new ExpressionSelector(SelectorKind.Symbols, [.. symbols.Distinct()], [.. names]);
    }

    internal static ExpressionSelector Create(IReadOnlyList<string> names)
    {
        if (names.Count == 0)
            throw new ArgumentException("At least one variable must be named.", nameof(names));
        if (names.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Variable names must not be empty.", nameof(names));

        return new ExpressionSelector(SelectorKind.Variables, [], [.. names.Distinct(StringComparer.Ordinal)]);
    }

    private ExpressionSelector(SelectorKind kind, ValueArray<Symbol> symbols, ValueArray<string> variableNames)
        : this(kind)
    {
        this.symbols = symbols;
        this.variableNames = variableNames;
    }

    /// <summary>Gets a text for the descriptions of rules.</summary>
    internal string Description
    {
        get
        {
            return kind switch
            {
                SelectorKind.Symbols => string.Join(
                    " or ", symbols.Where(symbol => symbol is not VariableSymbol).Select(symbol => symbol.Name).Concat(variableNames.Select(Quote))),
                SelectorKind.Variables => string.Join(" or ", variableNames.Select(Quote)),
                SelectorKind.AnyVariable => "a variable",
                SelectorKind.AnyConstant => "a constant",
                _ => "a terminal"
            };
        }
    }

    /// <summary>Returns whether the occurrence is one of the selected ones. Its children do not matter.</summary>
    public bool Matches(ExpressionPoint point) => Matches(point.Node);

    /// <summary>Returns whether a position of a part that is still being built has a selected symbol. A pending one has none.</summary>
    public bool Matches(ExpressionTreeBuilder.Position position) => !position.IsPending && Matches(position.Node!);

    /// <summary>Requires that a formula has at most this many of the selected occurrences together.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number is negative.</exception>
    public ExpressionRule AtMost(int count) => new CountRule(this, Minimum: 0, ThrowIfNegative(count));

    /// <summary>Requires that a formula has at least this many of the selected occurrences together.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number is negative.</exception>
    public ExpressionRule AtLeast(int count) => new CountRule(this, ThrowIfNegative(count), Maximum: null);

    /// <summary>Requires that a formula has exactly this many of the selected occurrences together.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number is negative.</exception>
    public ExpressionRule Exactly(int count) => new CountRule(this, ThrowIfNegative(count), count);

    /// <summary>Requires that none of the selected occurrences lies inside another one, at any distance.</summary>
    public ExpressionRule NoNesting() => MaximumNesting(1);

    /// <summary>Requires that each way from the root to a leaf has at most this many of the selected occurrences.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number is negative.</exception>
    public ExpressionRule MaximumNesting(int count) => new NestingRule(this, ThrowIfNegative(count));

    /// <summary>Requires that none of the selected occurrences lies inside one that <paramref name="ancestors"/> selects, at any distance.</summary>
    public ExpressionRule NotInside(ExpressionSelector ancestors) => new NotInsideRule(this, ancestors);

    internal bool Matches(ExpressionNode node) => Matches(node.Symbol, (node as ExpressionNode<string>)?.Value);

    /// <summary>Returns whether the search space can create a selected occurrence as far as its symbols and its grammar tell.</summary>
    internal bool CanMatch(ExpressionTreeSearchSpace searchSpace)
    {
        if (searchSpace.ResolvedGrammar is CompiledGrammar grammar)
        {
            // A pattern for any parameter also accepts those with bounds, which are symbols of their own.
            return grammar.Steps.Any(step => Matches(step.Pattern.Sample))
                || searchSpace.Symbols.OfType<ParameterSymbol>().Any(parameter => Matches(parameter, variableName: null) && grammar.Accepts(parameter));
        }

        return searchSpace.Symbols.Any(symbol => symbol is VariableSymbol group ? group.Variables.Any(name => Matches(group, name)) : Matches(symbol, null));
    }

    /// <summary>Returns the names that no variable of the search space has.</summary>
    internal IEnumerable<string> FindUnknownVariables(ExpressionTreeSearchSpace searchSpace) => variableNames.Where(name => !searchSpace.HasVariable(name));

    private bool Matches(Symbol symbol, string? variableName)
    {
        return kind switch
        {
            SelectorKind.AnyVariable => symbol is VariableSymbol,
            SelectorKind.AnyConstant => symbol is ConstantSymbol,
            SelectorKind.AnyTerminal => symbol.Arity == 0,
            _ when symbol is VariableSymbol => variableNames.Contains(variableName!),
            _ => ContainsDeclaration(symbol)
        };
    }

    // The rules ask this for every node at every step of a new formula.
    private bool ContainsDeclaration(Symbol symbol)
    {
        foreach (var selected in symbols.AsSpan())
        {
            if (symbol.IsSameDeclaration(selected))
                return true;
        }

        return false;
    }

    private static string Quote(string name) => $"'{name}'";

    private static int ThrowIfNegative(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return count;
    }
}

internal enum SelectorKind
{
    Symbols,
    Variables,
    AnyVariable,
    AnyConstant,
    AnyTerminal
}
