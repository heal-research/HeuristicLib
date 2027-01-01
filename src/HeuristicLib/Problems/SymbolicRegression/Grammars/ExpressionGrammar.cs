namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Describes the formulas that are allowed by the patterns from which they can be written.</summary>
/// <remarks>
/// <para>
/// A formula belongs to the grammar if the nonterminal <see cref="Start"/> can become this formula by replacing
/// nonterminals with one of their patterns. It does not matter in how many ways this works, or what the weights are.
/// </para>
/// <para>
/// A variable matches by its name and a constant by its value. A parameter matches by its number type and its name, and by
/// its bounds if the pattern states some. A pattern with a declared <see cref="ParameterSymbol"/> wants exactly this
/// declaration of a named parameter. The value of a parameter never matters. A start that the pattern gives is only used
/// when a search creates a formula.
/// </para>
/// <para>
/// Set <see cref="ExpressionTreeSearchSpace.Grammar"/> to restrict a search. The grammar only describes the structure. The
/// search space also checks the length, the depth and the types.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var model = new Nonterminal("model");
/// var input = new Nonterminal("input");
/// var grammar = new ExpressionGrammar(model,
/// [
///     model.Produces(model + model),
///     model.Produces(Log(input)),
///     model.Produces(input, weight: 3),
///     .. input.ProducesAny(Variable("x"), Variable("y"))
/// ]);
/// </code>
/// </example>
public sealed record ExpressionGrammar
{
    /// <summary>Creates a grammar.</summary>
    /// <param name="start">The category of whole formulas.</param>
    /// <param name="productions">The ways to write a part of each category.</param>
    /// <exception cref="ArgumentException">
    /// A category has no production, the start never ends in a formula, categories only name each other in a circle, a
    /// category has the same pattern twice, a weight is not finite and positive, or the productions declare one parameter in
    /// different ways. The message names all of these mistakes. A pattern that is nested too deeply is reported alone, so it can
    /// hide the others.
    /// </exception>
    public ExpressionGrammar(Nonterminal start, IReadOnlyList<Production> productions)
    {
        Start = start;
        Productions = productions.ToValueArray();
        var reader = new GrammarReader(start, Productions);
        if (reader.Problems.Count > 0)
            throw new ArgumentException($"The grammar is not valid. {string.Join(" ", reader.Problems)}", nameof(productions));

        Compiled = reader.Result;
    }

    /// <summary>Gets the category of whole formulas.</summary>
    public Nonterminal Start { get; }

    public ValueArray<Production> Productions { get; }

    /// <summary>The productions, split into steps that each add one node.</summary>
    internal CompiledGrammar Compiled { get; }

    /// <summary>Returns whether the grammar allows the formula.</summary>
    public bool Contains(ExpressionTree tree) => Compiled.Match(tree.Root).Contains(position: 0, CompiledGrammar.StartCategory);

    /// <summary>Returns the categories to which the whole formula belongs, in the order in which the productions define them.</summary>
    public ValueArray<Nonterminal> GetMatchingNonterminals(ExpressionTree tree)
    {
        var matches = Compiled.Match(tree.Root);
        return Productions
            .Select(production => production.Head)
            .Distinct()
            .Where(nonterminal => matches.Contains(position: 0, Compiled.FindCategory(nonterminal)))
            .ToValueArray();
    }

    /// <remarks>Everything else follows from the start and the productions.</remarks>
    public bool Equals(ExpressionGrammar? other) => other is not null && Start.Equals(other.Start) && Productions.Equals(other.Productions);

    public override int GetHashCode() => HashCode.Combine(Start, Productions);
}
