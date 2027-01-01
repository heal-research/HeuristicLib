namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>One way to write a part of a category. <see cref="Nonterminal.Produces"/> creates it.</summary>
public sealed record Production
{
    internal Production(Nonterminal head, ExpressionDraft pattern, double weight)
    {
        Head = head;
        Pattern = pattern;
        Weight = weight;
    }

    /// <summary>Gets the category.</summary>
    public Nonterminal Head { get; }

    /// <summary>Gets the formula, in which nonterminals stand for further parts.</summary>
    public ExpressionDraft Pattern { get; }

    /// <summary>Gets how often a random choice takes this production, compared with the others of the category.</summary>
    public double Weight { get; }
}
