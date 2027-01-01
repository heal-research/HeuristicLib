namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Limits how many selected occurrences a whole formula has.</summary>
internal sealed record CountRule(ExpressionSelector Selector, int Minimum, int? Maximum) : ExpressionRule
{
    public override string Description
    {
        get
        {
            var count = Maximum switch
            {
                null => $"at least {Minimum}",
                int maximum when maximum == Minimum => $"exactly {maximum}",
                int maximum => $"at most {maximum}"
            };
            return $"{count} of {Selector.Description}";
        }
    }

    public override bool IsSatisfiedBy(ExpressionTree tree)
    {
        var count = Count(tree.Root);
        return count >= Minimum && !(count > Maximum);
    }

    protected override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root)
    {
        var positions = root.TraversePreOrder().ToArray();
        var count = positions.Count(Selector.Matches);
        if (placement.Destination is ExpressionPoint destination)
            count += Count(destination.Tree.Root) - Count(destination.Node);
        if (count > Maximum)
            return true;

        // Every open position can become at least one occurrence.
        var missing = Minimum - count;
        var pending = Array.FindAll(positions, position => position.IsPending);
        if (missing <= pending.Length)
            return false;

        var openLength = root.MaximumLength - (positions.Length - pending.Length);
        return missing > Math.Min(openLength, pending.Sum(position => GetLongestLength(placement, position)));
    }

    protected override ValueArray<ExpressionPoint> FindViolations(ExpressionTree tree)
    {
        return Maximum is int maximum ? tree.RootPoint.TraversePreOrder().Where(Selector.Matches).Skip(maximum).ToValueArray() : [];
    }

    protected override string? FindMistake(ExpressionTreeSearchSpace searchSpace)
    {
        if (FindUnknownVariable(searchSpace, Selector) is string mistake)
            return mistake;
        if (Minimum > 0 && !Selector.CanMatch(searchSpace))
            return "No formula of the search space has such an occurrence.";

        return Minimum > searchSpace.MaximumLength ? $"The maximum length is only {searchSpace.MaximumLength}." : null;
    }

    private int Count(ExpressionNode root) => root.ListPreOrder().Count(Selector.Matches);

    // The sum of several of them stays far below the largest long.
    private static long GetLongestLength(ExpressionPlacement placement, ExpressionTreeBuilder.Position position)
    {
        return position.Depth == placement.MaximumDepth - 1 ? 1 : position.MaximumLength;
    }
}
