using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Replaces one operation occurrence with a terminal sampled from the search space.</summary>
/// <remarks>
/// Described as shrink mutation by Poli, Langdon and McPhee (2008), A Field Guide to Genetic Programming, Lulu.com.
/// </remarks>
public sealed record ShrinkSubtreeMutator
    : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
{
    public override ExpressionTree MutateCandidate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        return Mutate(parent, random, searchSpace);
    }

    public static ExpressionTree Mutate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var candidates = parent.RootPoint.TraversePreOrder().Where(point => point.Node.Arity > 0).ToArray();
        if (candidates.Length == 0)
            return parent;

        if (searchSpace.HasPlacementRestrictions)
            return ShrinkRestricted(parent, candidates, random, searchSpace);

        var point = candidates[random.NextInt(candidates.Length)];
        var replacement = ExpressionTree.FromNode(searchSpace.SelectSymbol(0, random).CreateNode(random), random, parent);

        var changed = parent.Replace(point, replacement);
        return searchSpace.CanCalculate(changed.Root) ? changed : parent;
    }

    // Some places have no terminal that fits, such as one that needs a truth value.
    private static ExpressionTree ShrinkRestricted(ExpressionTree parent, ExpressionPoint[] candidates, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        foreach (var point in candidates.OrderBy(_ => random.NextDouble()))
        {
            var placement = searchSpace.GetPlacement(point);
            var builder = placement.CreateBuilder(LeafDepth.Exactly(1));
            if (builder.TryExpand(builder.Root, random) && builder.TryBuild(out var terminal) && placement.TryReplace(terminal, out var child))
                return child;
        }

        return parent;
    }
}
