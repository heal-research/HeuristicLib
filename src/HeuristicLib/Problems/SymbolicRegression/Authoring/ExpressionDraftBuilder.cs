using System.Diagnostics.CodeAnalysis;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Builds an expression, with the declarations of a search space if one is given and else with those of the draft.</summary>
internal sealed class ExpressionDraftBuilder : DraftBuilder
{
    private readonly IReadOnlyList<Symbol>? symbols;
    private readonly IRandomNumberGenerator? random;
    private readonly List<(ParameterSymbol Declaration, double? Start)> sharedStarts = [];

    private ExpressionDraftBuilder(IReadOnlyList<Symbol>? symbols, IRandomNumberGenerator? random)
    {
        this.symbols = symbols;
        this.random = random;
    }

    internal static ExpressionTree Build(ExpressionDraft draft, IReadOnlyList<Symbol>? symbols, IRandomNumberGenerator? random)
    {
        var builder = new ExpressionDraftBuilder(symbols, random);
        var root = draft.BuildNode(builder);
        SharedParameters.FindUsers(SharedParameters.GetUses(root), out var conflict);
        if (conflict is not null)
            throw new InvalidOperationException(conflict);

        // Shared values are drawn after those that the nodes hold.
        var values = builder.sharedStarts
            .Select(shared => new SharedParameter(shared.Declaration, shared.Start ?? shared.Declaration.CreateInitialNumber(random)))
            .ToValueArray();
        return new ExpressionTree(root, new SharedParameters(values));
    }

    /// <summary>Does the same as <see cref="Build"/>, but returns what is wrong with the draft instead of throwing.</summary>
    internal static bool TryBuild(
        ExpressionDraft draft, IReadOnlyList<Symbol>? symbols, IRandomNumberGenerator? random, [NotNullWhen(true)] out ExpressionTree? expression,
        [NotNullWhen(false)] out string? mistake)
    {
        try
        {
            expression = Build(draft, symbols, random);
            mistake = null;
            return true;
        }
        catch (InvalidOperationException exception)
        {
            expression = null;
            mistake = exception.Message;
            return false;
        }
    }

    internal override ExpressionNode BuildVariable(VariableDraft draft)
    {
        var term = $"variable '{draft.Name}'";
        var symbol = draft.Symbol is not null
            ? Resolve(draft.Symbol, term)
            : Resolve(new VariableSymbol([draft.Name]), candidate => candidate.Variables.Contains(draft.Name), term);
        return symbol.CreateNode(draft.Name);
    }

    internal override ExpressionNode BuildConstant(ConstantDraft draft) => new TerminalNode(Resolve(draft.Symbol, draft.Symbol.Name));

    protected override ExpressionNode BuildNewParameter(ParameterDraft draft)
    {
        var declaration = ResolveParameter(draft);
        if (declaration.ParameterName is null)
            return declaration.CreateOccurrence(draft.Start ?? declaration.CreateInitialNumber(random));

        sharedStarts.Add((declaration, draft.Start));
        return new TerminalNode(declaration);
    }

    internal override ExpressionNode BuildFunction(FunctionDraft draft)
    {
        var symbol = Resolve(draft.Symbol, draft.Accepts, draft.Symbol.Name);
        if (draft.FindStartProblem(symbol) is string problem)
            throw new InvalidOperationException(problem);

        AddSharedStarts(symbol, draft);
        var localValues = draft.LocalValues.IsEmpty || !symbol.SharedDeclarations.IsEmpty ? symbol.CreateLocalValues(random) : draft.LocalValues;
        return symbol.CreateNode(BuildInputs(draft.Inputs), localValues);
    }

    // On its own, because a deep formula must not need more stack.
    private void AddSharedStarts(FunctionSymbol symbol, FunctionDraft draft)
    {
        foreach (var (i, declaration) in symbol.SharedDeclarations.Index())
        {
            if (IsFirstUse(declaration.ParameterName!, draft with { Inputs = [] }))
                sharedStarts.Add((declaration, draft.LocalValues.IsEmpty ? null : draft.LocalValues[i]));
        }
    }

    internal override ExpressionNode BuildValue<TNodeValue>(ValueDraft<TNodeValue> draft)
    {
        return Resolve(draft.Symbol, draft.Symbol.Name).CreateNode(draft.Value, BuildInputs(draft.Inputs));
    }

    internal override ExpressionNode BuildArgument(ArgumentDraft draft)
    {
        throw new InvalidOperationException("The formula uses an argument of a function definition, which has no value outside of it.");
    }

    private ParameterSymbol ResolveParameter(ParameterDraft draft)
    {
        var kind = draft.Symbol.IsInteger ? "integer parameter" : "parameter";
        var term = draft.Symbol.ParameterName is string name ? $"{kind} '{name}'" : kind;
        var declaration = Resolve(draft.Symbol, draft.Accepts, term);
        return draft.Start is double start && declaration.FindStartProblem(start) is string problem
            ? throw new InvalidOperationException(problem)
            : declaration;
    }

    /// <summary>Returns the symbol to use for a declaration that is wanted exactly.</summary>
    private TSymbol Resolve<TSymbol>(TSymbol symbol, string term)
        where TSymbol : Symbol
    {
        return Resolve(symbol, candidate => candidate.Equals(symbol), term);
    }

    private TSymbol Resolve<TSymbol>(TSymbol symbolOfDraft, Func<TSymbol, bool> matches, string term)
        where TSymbol : Symbol
    {
        if (symbols is null)
            return symbolOfDraft;

        var matching = symbols.OfType<TSymbol>().Where(matches).ToArray();
        return matching.Length switch
        {
            1 => matching[0],
            0 => throw new InvalidOperationException($"Draft {term} does not match a symbol in the supplied search space."),
            _ => throw new InvalidOperationException($"Draft {term} matches multiple symbols in the supplied search space.")
        };
    }
}
