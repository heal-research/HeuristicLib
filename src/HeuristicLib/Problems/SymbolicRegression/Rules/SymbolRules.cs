namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Creates rules for the occurrences of a symbol.</summary>
/// <remarks>Use <see cref="ExpressionRule.AnyOf"/> for a rule that treats several symbols as one group.</remarks>
public static class SymbolRules
{
    extension(Symbol symbol)
    {
        /// <inheritdoc cref="ExpressionSelector.AtMost"/>
        public ExpressionRule AtMost(int count) => ExpressionRule.AnyOf(symbol).AtMost(count);

        /// <inheritdoc cref="ExpressionSelector.AtLeast"/>
        public ExpressionRule AtLeast(int count) => ExpressionRule.AnyOf(symbol).AtLeast(count);

        /// <inheritdoc cref="ExpressionSelector.Exactly"/>
        public ExpressionRule Exactly(int count) => ExpressionRule.AnyOf(symbol).Exactly(count);

        /// <inheritdoc cref="ExpressionSelector.NoNesting"/>
        public ExpressionRule NoNesting() => ExpressionRule.AnyOf(symbol).NoNesting();

        /// <inheritdoc cref="ExpressionSelector.MaximumNesting"/>
        public ExpressionRule MaximumNesting(int count) => ExpressionRule.AnyOf(symbol).MaximumNesting(count);

        /// <inheritdoc cref="ExpressionSelector.NotInside"/>
        public ExpressionRule NotInside(ExpressionSelector ancestors) => ExpressionRule.AnyOf(symbol).NotInside(ancestors);

        /// <summary>Requires that the symbol never lies inside one of the others, at any distance.</summary>
        /// <exception cref="ArgumentException">There is no other symbol.</exception>
        public ExpressionRule NotInside(params IReadOnlyList<Symbol> ancestors) => ExpressionRule.AnyOf(symbol).NotInside(ExpressionRule.AnyOf(ancestors));

        /// <summary>Requires that the only child of the symbol is one of the named variables.</summary>
        /// <exception cref="ArgumentException">
        /// The symbol does not have exactly one child, there is no name, or one is blank.
        /// </exception>
        public ExpressionRule OnlyOver(params IReadOnlyList<string> names) => symbol.OnlyOver(ExpressionRule.Variables(names));

        /// <summary>Requires that one child of the symbol is a selected one. What is below that child does not matter.</summary>
        /// <param name="children">The allowed children.</param>
        /// <param name="argument">The position of the child from 0. It can only be left out for a symbol with one child.</param>
        /// <exception cref="ArgumentException">The symbol has no child, or several and <paramref name="argument"/> is missing.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The symbol has no child at this position.</exception>
        public ExpressionRule OnlyOver(ExpressionSelector children, int? argument = null)
        {
            if (symbol.Arity == 0)
                throw new ArgumentException($"'{symbol.Name}' has no children, so it cannot stand over anything.", nameof(symbol));
            if (argument is null && symbol.Arity > 1)
                throw new ArgumentException($"'{symbol.Name}' has {symbol.Arity} children. State with 'argument' which one the rule means.", nameof(argument));
            if (argument < 0 || argument >= symbol.Arity)
                throw new ArgumentOutOfRangeException(nameof(argument), argument, $"'{symbol.Name}' has {symbol.Arity} children, which are numbered from 0.");

            return new OnlyOverRule(symbol, children, argument ?? 0);
        }
    }
}
