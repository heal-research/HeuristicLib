using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <remarks>
/// Described as point mutation by Poli, Langdon and McPhee (2008), A Field Guide to Genetic Programming, Lulu.com.
/// </remarks>
public sealed record NodeReplacementMutator
    : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
{
    public override ExpressionTree MutateCandidate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        return Mutate(parent, random, searchSpace);
    }

    public static ExpressionTree Mutate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var point = parent.GetPoint(random.NextInt(parent.Length));
        if (searchSpace.HasPlacementRestrictions)
            return searchSpace.GetPlacement(point).TryReplaceNode(random, out var child) ? child : parent;

        var replacementSymbol = searchSpace.SelectSymbol(point.Node.Arity, random);
        var replacement = replacementSymbol.CreateNode(random, [.. point.TraverseChildren().Select(child => child.Node)]);
        var changed = point.ReplaceWith(ExpressionTree.FromNode(replacement, random, parent));
        return searchSpace.CanCalculate(changed.Root) ? changed : parent;
    }
}
