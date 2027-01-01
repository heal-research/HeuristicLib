namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Names a category of formula parts in an <see cref="ExpressionGrammar"/>, such as "input" or "model".</summary>
/// <remarks>
/// A pattern uses it like any other draft and stands for every part of the category. A formula itself cannot contain it, so
/// building a draft with a nonterminal fails. Nonterminals with equal names are the same one.
/// </remarks>
public sealed record Nonterminal : ExpressionDraft
{
    public Nonterminal(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    public string Name { get; }

    /// <summary>States one way to write a part of this category.</summary>
    /// <param name="pattern">
    /// A formula in which nonterminals stand for further parts. It can be nested or be another nonterminal alone.
    /// </param>
    /// <param name="weight">
    /// How often a random choice takes it, compared with the other productions of this category. It must be finite and
    /// positive, which <see cref="ExpressionGrammar"/> checks. It does not change which formulas are allowed.
    /// </param>
    public Production Produces(ExpressionDraft pattern, double weight = 1.0) => new(this, pattern, weight);

    /// <summary>States several ways with the weight 1, such as one for each column.</summary>
    public ValueArray<Production> ProducesAny(params IReadOnlyList<ExpressionDraft> patterns) => [.. patterns.Select(pattern => Produces(pattern))];

    internal override ExpressionNode BuildNode(DraftBuilder builder)
    {
        throw new InvalidOperationException($"The formula uses the nonterminal '{Name}', which only the patterns of a grammar can contain.");
    }
}
