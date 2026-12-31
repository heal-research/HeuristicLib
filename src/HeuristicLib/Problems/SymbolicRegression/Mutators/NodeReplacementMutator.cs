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
            return ReplaceRestricted(parent, point, random, searchSpace);

        var replacementSymbol = searchSpace.SelectSymbol(point.Node.Arity, random);
        var replacement = replacementSymbol.CreateNode(random, [.. point.TraverseChildren().Select(child => child.Node)]);
        var changed = point.ReplaceWith(ExpressionTree.FromNode(replacement, random, parent));
        return searchSpace.CanCalculate(changed.Root) ? changed : parent;
    }

    // The children stay, so only a symbol that calculates with their types fits.
    private static ExpressionTree ReplaceRestricted(ExpressionTree parent, ExpressionPoint point, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var placement = searchSpace.GetPlacement(point);
        var weights = searchSpace.SelectionWeights;
        var candidates = searchSpace.Symbols.Index().Where(entry => entry.Item.Arity == point.Node.Arity).ToList();
        while (candidates.Count > 0)
        {
            var sampler = new WeightedIndexSampler(candidates.Count, weights.IsEmpty ? null : [.. candidates.Select(entry => weights[entry.Index])]);
            var selected = sampler.Sample(random);
            if (placement.TryReplaceSymbol(candidates[selected].Item, random, out var child))
                return child;

            candidates.RemoveAt(selected);
        }

        return parent;
    }
}
