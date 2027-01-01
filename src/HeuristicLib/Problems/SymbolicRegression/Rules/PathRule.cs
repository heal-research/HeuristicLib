namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>A rule that a single occurrence breaks because of what stands above it.</summary>
internal abstract record PathRule : ExpressionRule
{
    /// <summary>Returns whether an occurrence matters for those below it.</summary>
    protected abstract bool CountsAbove(ExpressionNode node);

    /// <summary>Returns whether an occurrence breaks the rule.</summary>
    /// <param name="node">The occurrence.</param>
    /// <param name="parent">The parent, or <see langword="null"/> for the root of the formula.</param>
    /// <param name="childIndex">The position among the children of the parent.</param>
    /// <param name="countAbove">The number of its ancestors for which <see cref="CountsAbove"/> holds.</param>
    protected abstract bool IsBrokenBy(ExpressionNode node, ExpressionNode? parent, int childIndex, int countAbove);

    public sealed override bool IsSatisfiedBy(ExpressionTree tree)
    {
        return !FindBroken(tree.Root, getNode: static node => node, getChild: static (node, index) => node.GetChild(index)).Any();
    }

    protected sealed override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root)
    {
        var countAbove = 0;
        for (var ancestor = placement.Destination?.Parent; ancestor is not null; ancestor = ancestor.Parent)
            countAbove += CountsAbove(ancestor.Node) ? 1 : 0;

        return FindBroken(
            root, getNode: static position => position.Node, getChild: static (position, index) => position.Child(index),
            placement.Destination?.Parent?.Node, placement.Destination?.ChildIndexValue ?? 0, countAbove).Any();
    }

    protected sealed override ValueArray<ExpressionPoint> FindViolations(ExpressionTree tree)
    {
        return FindBroken(tree.RootPoint, getNode: static point => point.Node, getChild: static (point, index) => point.Child(index)).ToValueArray();
    }

    /// <summary>Finds the occurrences that break the rule, each before those below it. A place without a node breaks nothing.</summary>
    private IEnumerable<T> FindBroken<T>(
        T root, Func<T, ExpressionNode?> getNode, Func<T, int, T> getChild, ExpressionNode? rootParent = null, int rootChildIndex = 0, int countAboveRoot = 0)
    {
        var open = new Stack<(T Place, ExpressionNode? Parent, int ChildIndex, int CountAbove)>();
        open.Push((root, rootParent, rootChildIndex, countAboveRoot));
        while (open.TryPop(out var entry))
        {
            if (getNode(entry.Place) is not ExpressionNode node)
                continue;
            if (IsBrokenBy(node, entry.Parent, entry.ChildIndex, entry.CountAbove))
                yield return entry.Place;

            var countAbove = entry.CountAbove + (CountsAbove(node) ? 1 : 0);
            for (var i = node.Arity - 1; i >= 0; i--)
                open.Push((getChild(entry.Place, i), node, i, countAbove));
        }
    }
}

/// <summary>Limits how many selected occurrences lie on one way from the root to a leaf.</summary>
internal sealed record NestingRule(ExpressionSelector Selector, int Maximum) : PathRule
{
    public override string Description => Maximum == 1 ? $"{Selector.Description} not inside itself" : $"at most {Maximum} levels of {Selector.Description}";

    protected override bool CountsAbove(ExpressionNode node) => Selector.Matches(node);

    protected override bool IsBrokenBy(ExpressionNode node, ExpressionNode? parent, int childIndex, int countAbove)
    {
        return countAbove >= Maximum && Selector.Matches(node);
    }

    protected override string? FindMistake(ExpressionTreeSearchSpace searchSpace) => FindUnknownVariable(searchSpace, Selector);
}

/// <summary>Keeps selected occurrences out of the parts below others.</summary>
internal sealed record NotInsideRule(ExpressionSelector Selector, ExpressionSelector Ancestors) : PathRule
{
    public override string Description => $"{Selector.Description} not inside {Ancestors.Description}";

    protected override bool CountsAbove(ExpressionNode node) => Ancestors.Matches(node);

    protected override bool IsBrokenBy(ExpressionNode node, ExpressionNode? parent, int childIndex, int countAbove)
    {
        return countAbove > 0 && Selector.Matches(node);
    }

    protected override string? FindMistake(ExpressionTreeSearchSpace searchSpace) => FindUnknownVariable(searchSpace, Selector, Ancestors);
}

/// <summary>Limits what one child of a symbol can be.</summary>
internal sealed record OnlyOverRule(Symbol Symbol, ExpressionSelector Children, int Argument) : PathRule
{
    public override string Description => $"{Symbol.Name} only over {Children.Description}{(Symbol.Arity == 1 ? "" : $" as argument {Argument}")}";

    protected override bool CountsAbove(ExpressionNode node) => false;

    protected override bool IsBrokenBy(ExpressionNode node, ExpressionNode? parent, int childIndex, int countAbove)
    {
        return parent is not null && childIndex == Argument && Symbol.IsSameDeclaration(parent.Symbol) && !Children.Matches(node);
    }

    protected override string? FindMistake(ExpressionTreeSearchSpace searchSpace) => FindUnknownVariable(searchSpace, Children);
}
