using System.Globalization;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>What a pattern says about one node, without its children.</summary>
/// <param name="Symbol">The symbol with which a search creates the node.</param>
/// <param name="Draft">The part of the pattern. Its inputs do not matter.</param>
/// <param name="Occurrence">The node with its data and placeholders as children, unless a search draws the data.</param>
internal sealed record NodePattern(Symbol Symbol, ExpressionDraft Draft, ExpressionNode? Occurrence = null)
{
    /// <summary>Gets a node with which to ask for types.</summary>
    internal ExpressionNode Sample => Occurrence ?? new TerminalNode(Symbol);

    /// <summary>Gets the number at which a new parameter starts, or <see langword="null"/> to start as declared.</summary>
    internal double? Start => (Draft as ParameterDraft)?.Start;

    /// <summary>Gets the values inside a new occurrence of a function. It is empty to start as declared.</summary>
    internal ValueArray<double> LocalValues => Draft is FunctionDraft { LocalValues: { IsEmpty: false } values } ? values : [];

    /// <summary>Returns the start of one of the named parameters of the symbol, or <see langword="null"/> to start as declared.</summary>
    internal double? GetSharedStart(int index) => LocalValues.IsEmpty ? Start : LocalValues[index];

    /// <summary>Gets what a node must have to match the pattern.</summary>
    internal NodeKey Key
    {
        get
        {
            return Draft switch
            {
                VariableDraft variable => new NodeKey(VariableName: variable.Name),
                ParameterDraft { IsExplicit: true, Symbol.ParameterName: not null } named => new NodeKey(named.Symbol),
                ParameterDraft parameter => NodeKey.Create(parameter.Symbol, hasBounds: parameter.IsExplicit || parameter.HasBounds),
                _ when Occurrence is not null => new NodeKey(Occurrence: Occurrence),
                _ => new NodeKey(Symbol)
            };
        }
    }

    /// <summary>Returns the same pattern with the declarations of a list of symbols.</summary>
    /// <param name="symbols">The symbols.</param>
    /// <param name="problem">Why it is not possible.</param>
    internal NodePattern? Resolve(ValueArray<Symbol> symbols, out string? problem)
    {
        var matching = symbols.Where(IsWanted).ToArray();

        // A parameter without bounds also fits to those with bounds, but the pattern has a symbol of its own.
        if (matching.Length > 1 && matching.Contains(Symbol))
            matching = [Symbol];

        problem = matching.Length switch
        {
            0 => $"The symbols of the search space do not include {Describe()}.",
            > 1 => $"Several symbols of the search space match {Describe()}.",
            _ when Start is double start && matching[0] is ParameterSymbol parameter && !parameter.IsValidNumber(start) =>
                $"{parameter.Description} cannot start at {start.ToString(CultureInfo.InvariantCulture)}. {parameter.ValidValues}",
            _ when Draft is FunctionDraft draft && matching[0] is FunctionSymbol function => draft.FindStartProblem(function),
            _ => null
        };
        if (problem is not null)
            return null;

        return Draft is VariableDraft variable && matching[0] is VariableSymbol group
            ? CreateVariable(group, variable)
            : this with { Symbol = matching[0] };
    }

    internal static NodePattern CreateVariable(VariableSymbol symbol, VariableDraft draft) => new(symbol, draft, symbol.CreateNode(draft.Name));

    private bool IsWanted(Symbol candidate)
    {
        return Draft switch
        {
            VariableDraft { Symbol: null } variable => candidate is VariableSymbol group && group.Variables.Contains(variable.Name),
            ParameterDraft parameter => candidate is ParameterSymbol declaration && parameter.Accepts(declaration),
            FunctionDraft function => candidate is FunctionSymbol symbol && function.Accepts(symbol),
            _ => candidate.Equals(Symbol)
        };
    }

    private string Describe()
    {
        return Draft switch
        {
            VariableDraft variable => $"the variable '{variable.Name}'",
            ParameterDraft { Symbol.ParameterName: string name } => $"the parameter '{name}'",
            ParameterDraft { Symbol.IsInteger: true } => "an integer parameter",
            ParameterDraft => "a parameter",
            _ => $"'{Symbol.Name}'"
        };
    }
}

/// <summary>What decides whether a node matches a pattern. Exactly one of the values is set.</summary>
/// <param name="Symbol">A symbol that says everything about the node, apart from the values of its parameters.</param>
/// <param name="Occurrence">A node with its data and placeholders as children.</param>
/// <param name="VariableName">The name of a variable.</param>
/// <param name="Parameter">A parameter by what a pattern says about it.</param>
internal readonly record struct NodeKey(
    Symbol? Symbol = null, ExpressionNode? Occurrence = null, string? VariableName = null, ParameterKey? Parameter = null)
{
    /// <summary>Returns the key of all patterns that the node matches. It must not be a parameter.</summary>
    internal static NodeKey Create(ExpressionNode node)
    {
        return node switch
        {
            ExpressionNode<string> { Symbol: VariableSymbol } variable => new NodeKey(VariableName: variable.Value),
            _ when TypeTable.HasOccurrenceData(node.Symbol) => new NodeKey(Occurrence: node.WithChildren(TypeTable.CreatePlaceholders(node.Arity).AsSpan())),
            _ => new NodeKey(node.Symbol)
        };
    }

    internal static NodeKey Create(ParameterSymbol parameter, bool hasBounds)
    {
        return new NodeKey(Parameter: new ParameterKey(
            parameter.ParameterName, parameter.IsInteger, hasBounds, hasBounds ? parameter.LowerBound : null, hasBounds ? parameter.UpperBound : null));
    }
}

/// <param name="Name">The name, or <see langword="null"/> if every occurrence has a value of its own.</param>
/// <param name="IsInteger">The number type.</param>
/// <param name="HasBounds">Whether the bounds matter.</param>
/// <param name="LowerBound">The smallest value, if the bounds matter.</param>
/// <param name="UpperBound">The largest value, if the bounds matter.</param>
internal readonly record struct ParameterKey(string? Name, bool IsInteger, bool HasBounds, double? LowerBound, double? UpperBound);
