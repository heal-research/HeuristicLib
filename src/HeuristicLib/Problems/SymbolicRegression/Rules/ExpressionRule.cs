namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>A single condition for the structure of a formula, such as that a logarithm only stands over certain variables.</summary>
/// <remarks>
/// <para>
/// Put rules into <see cref="ExpressionTreeSearchSpace.Rules"/>. All of them must hold. The methods of a symbol in
/// <see cref="SymbolRules"/> and those of an <see cref="ExpressionSelector"/> create the usual ones. They speak about the
/// formula as written: an occurrence counts at each of its places, also if its value has no effect.
/// </para>
/// <para>
/// Derive from this type for a condition of your own. It must be immutable, always give the same answer for the same
/// formula, and not depend on the value of a parameter, because fitting changes that value. A rule that combines others can
/// only ask <see cref="IsSatisfiedBy"/> of them, because the other answers of a rule are for the search alone.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// Rules =
/// [
///     Symbols.Logarithm.OnlyOver("pressure", "speed"),
///     Symbols.Exponential.NoNesting(),
///     ExpressionRule.AnyOf(Symbols.Sine, Symbols.Cosine).AtMost(2),
///     ExpressionRule.RequireVariable("pressure")
/// ]
/// </code>
/// </example>
public abstract record ExpressionRule
{
    /// <summary>Gets a short text for messages, such as "at most 2 of sin or cos".</summary>
    public abstract string Description { get; }

    /// <summary>Selects each variable.</summary>
    public static ExpressionSelector AnyVariable { get; } = new(SelectorKind.AnyVariable);

    /// <summary>Selects each fixed constant. A parameter is none, because its value can change.</summary>
    public static ExpressionSelector AnyConstant { get; } = new(SelectorKind.AnyConstant);

    /// <summary>Selects everything without children.</summary>
    public static ExpressionSelector AnyTerminal { get; } = new(SelectorKind.AnyTerminal);

    /// <summary>Selects the occurrences of several symbols. Rules treat them as one group.</summary>
    /// <param name="symbols">
    /// The symbols, as in <see cref="ExpressionTreeSearchSpace.Symbols"/>. A variable symbol selects by the names, and an
    /// unnamed parameter by its number type and bounds.
    /// </param>
    /// <exception cref="ArgumentException">There is no symbol.</exception>
    public static ExpressionSelector AnyOf(params IReadOnlyList<Symbol> symbols) => ExpressionSelector.Create(symbols);

    /// <summary>Selects the variables with certain names. Rules treat them as one group.</summary>
    /// <exception cref="ArgumentException">There is no name, or one is blank.</exception>
    public static ExpressionSelector Variables(params IReadOnlyList<string> names) => ExpressionSelector.Create(names);

    /// <summary>Requires that a variable occurs at least once.</summary>
    /// <exception cref="ArgumentException">The name is blank.</exception>
    public static ExpressionRule RequireVariable(string name) => Variables(name).AtLeast(1);

    /// <summary>Returns whether a complete formula follows the rule.</summary>
    public abstract bool IsSatisfiedBy(ExpressionTree tree);

    /// <summary>Returns whether a part that is still being built can certainly no longer lead to a formula that follows the rule.</summary>
    /// <param name="placement">
    /// The place of the part. <see cref="ExpressionPlacement.Destination"/> and
    /// <see cref="ExpressionPlacement.TraverseRetainedPoints"/> show the rest of the formula.
    /// </param>
    /// <param name="root">The root of the part. It includes the expansion in question. Do not keep it.</param>
    /// <remarks>
    /// A search asks after each expansion and takes it back if the answer is <see langword="true"/>. Without an override, the
    /// answer is always <see langword="false"/>, and only the finished formula decides. Return <see langword="true"/> only
    /// if no way to complete the part helps, because a wrong answer hides valid formulas from the search.
    /// </remarks>
    protected virtual bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root) => false;

    /// <summary>Finds the places that show why a formula does not follow the rule. By default there are none.</summary>
    /// <remarks><see cref="ExpressionTreeSearchSpace.GetRuleViolations"/> only asks if <see cref="IsSatisfiedBy"/> is <see langword="false"/>.</remarks>
    protected virtual ValueArray<ExpressionPoint> FindViolations(ExpressionTree tree) => [];

    /// <summary>
    /// Returns a mistake that makes the rule useless in a search space, such as a misspelled name, or <see langword="null"/>. By
    /// default, there is none.
    /// </summary>
    /// <param name="searchSpace">The search space that has the rule.</param>
    /// <returns>A whole sentence, such as "No variable is called 'presure'."</returns>
    /// <remarks>
    /// The validation before a run asks for it, and then the run does not start. The message names the rule and ends with the
    /// returned sentence. <see cref="ExpressionTreeSearchSpace.Contains"/> never asks.
    /// </remarks>
    protected virtual string? FindMistake(ExpressionTreeSearchSpace searchSpace) => null;

    /// <summary>Reports a name without a variable, because it is probably misspelled and the rule would quietly forbid too much.</summary>
    private protected static string? FindUnknownVariable(ExpressionTreeSearchSpace searchSpace, params ReadOnlySpan<ExpressionSelector> selectors)
    {
        foreach (var selector in selectors)
        {
            if (selector.FindUnknownVariables(searchSpace).FirstOrDefault() is string name)
                return $"No variable is called '{name}'.";
        }

        return null;
    }

    internal bool Rejects(ExpressionPlacement placement, ExpressionTreeBuilder.Position root) => RejectsPartial(placement, root);

    internal string? DescribeMistake(ExpressionTreeSearchSpace searchSpace) => FindMistake(searchSpace);

    internal RuleViolation CreateViolation(ExpressionTree tree) => new(this, FindViolations(tree));
}
