using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>What the creators share for search spaces in which not every formula is possible.</summary>
internal static class FormulaCreation
{
    private const int MaximumAttempts = 100;

    /// <summary>Creates a whole formula, and tries again if one does not fit.</summary>
    internal static ExpressionTree Create(ExpressionTreeSearchSpace searchSpace, Func<ExpressionPlacement, ExpressionTree?> create)
    {
        return TryCreate(searchSpace, create) ?? throw CreateFailure(searchSpace);
    }

    /// <summary>Does the same as <see cref="Create"/>, but returns <see langword="null"/> after the last attempt.</summary>
    internal static ExpressionTree? TryCreate(ExpressionTreeSearchSpace searchSpace, Func<ExpressionPlacement, ExpressionTree?> create)
    {
        var placement = searchSpace.GetRootPlacement();
        for (var attempt = 0; attempt < MaximumAttempts; attempt++)
        {
            if (create(placement) is ExpressionTree tree && placement.Allows(tree))
                return tree;
        }

        return null;
    }

    internal static RetryableOperationException CreateFailure(ExpressionTreeSearchSpace searchSpace)
    {
        var kind = searchSpace.RequiredResult is ExpressionType required ? $"formula that returns {required}" : "formula";
        var reason = searchSpace.FindMissingFormulaReason(searchSpace.MaximumDepth);
        return new RetryableOperationException(
            $"No {kind} was found in {MaximumAttempts} attempts, with a length of at most {searchSpace.MaximumLength} and a depth of at most "
            + $"{searchSpace.MaximumDepth}.{(reason is null ? "" : $" There is none. {reason}")}");
    }

    /// <summary>Expands a position and everything below it, each part before the next, and gives every part a random share of the length.</summary>
    internal static bool TryExpandInOrder(ExpressionTreeBuilder builder, ExpressionTreeBuilder.Position position, IRandomNumberGenerator random, int maximumLength)
    {
        var open = new Stack<ExpressionTreeBuilder.Position>([position]);
        while (open.TryPop(out var next))
        {
            // What is left for a part depends on everything before it, so this asks only now.
            if (!builder.TryExpand(next, random, maximumSubtreeLength: next == position ? maximumLength : DrawLength(next, random)))
                return false;

            foreach (var child in next.TraverseChildren().Reverse())
                open.Push(child);
        }

        return true;
    }

    /// <summary>Draws a length among those that a part can have.</summary>
    internal static int DrawLength(ExpressionTreeBuilder.Position position, IRandomNumberGenerator random)
    {
        var (shortest, longest) = position.GetLengthRange();
        return shortest == longest ? shortest : random.NextInt(shortest, longest, inclusiveHigh: true);
    }

    /// <summary>Removes a random position from a list whose order does not matter.</summary>
    internal static ExpressionTreeBuilder.Position TakeRandom(List<ExpressionTreeBuilder.Position> positions, IRandomNumberGenerator random)
    {
        var index = random.NextInt(positions.Count);
        var position = positions[index];
        positions[index] = positions[^1];
        positions.RemoveAt(positions.Count - 1);
        return position;
    }

    /// <summary>Reports a search space that certainly has no formula.</summary>
    /// <param name="context">The validation.</param>
    /// <param name="maximumDepth">The largest depth that the creator uses, or <see langword="null"/> for that of the search space.</param>
    /// <returns>Whether there can be one and nothing else is wrong.</returns>
    internal static bool RequireFormula(ValidationContext context, int? maximumDepth = null)
    {
        if (context.SearchSpace is not ExpressionTreeSearchSpace searchSpace)
            return true;

        var problems = searchSpace.FindProblems(maximumDepth);
        foreach (var problem in problems)
            context.Require(false, $"cannot use this search space. {problem}");

        return problems.IsEmpty;
    }

    /// <summary>Reports a search space in which no creator finds a formula whose leaves all have the same depth.</summary>
    /// <returns>Whether there can be one.</returns>
    internal static bool RequireFullFormula(ValidationContext context)
    {
        if (!RequireFormula(context))
            return false;
        if (context.SearchSpace is not ExpressionTreeSearchSpace { HasPlacementRestrictions: true } searchSpace)
            return true;

        var isPossible = searchSpace.GetRootPlacement().GetCandidateFullDepths().Any();
        context.Require(isPossible, "finds no formula in this search space whose leaves all have the same depth");
        return isPossible;
    }

    /// <summary>Reports a depth above that of the search space.</summary>
    internal static bool RequireDepth(ValidationContext context, IParameter parameter, int depth, ExpressionTreeSearchSpace searchSpace)
    {
        context.Require(depth <= searchSpace.MaximumDepth, parameter, $"must not exceed {searchSpace.MaximumDepth}, the maximum depth of the search space");
        return depth <= searchSpace.MaximumDepth;
    }

    /// <summary>Reports a depth above that of the search space or, without restrictions, above that of its deepest full tree.</summary>
    internal static void RequireFullDepth(ValidationContext context, IParameter parameter, int depth, ExpressionTreeSearchSpace searchSpace)
    {
        if (!RequireDepth(context, parameter, depth, searchSpace) || searchSpace.HasPlacementRestrictions)
            return;

        var feasible = FullTreeCreator.GetMaximumFeasibleDepth(searchSpace);
        context.Require(depth <= feasible, parameter, $"must not exceed {feasible}, the depth of the deepest full tree in the search space");
    }

    internal static void ThrowIfInvalidLength(int? requestedLength, int maximumLength)
    {
        if (requestedLength <= 0 || requestedLength > maximumLength)
            throw new ArgumentOutOfRangeException(nameof(requestedLength));
    }

    /// <summary>Throws if a formula part must know its place, which the caller cannot tell.</summary>
    internal static void ThrowIfRestricted(ExpressionTreeSearchSpace searchSpace)
    {
        if (searchSpace.HasPlacementRestrictions)
            throw new ArgumentException($"In this search space, not every part fits everywhere. Use {nameof(ExpressionPlacement)}.{nameof(ExpressionPlacement.TryCreate)}, which knows the place.", nameof(searchSpace));
    }
}
