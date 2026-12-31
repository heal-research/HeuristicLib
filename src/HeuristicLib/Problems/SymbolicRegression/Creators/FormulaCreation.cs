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
        var placement = searchSpace.GetRootPlacement();
        for (var attempt = 0; attempt < MaximumAttempts; attempt++)
        {
            if (create(placement) is ExpressionTree tree && placement.Allows(tree))
                return tree;
        }

        var kind = searchSpace.RequiredResult is ExpressionType required ? $"formula that returns {required}" : "formula";
        var reason = searchSpace.FindMissingFormulaReason(searchSpace.MaximumDepth);
        throw new RetryableOperationException(
            $"No {kind} was found in {MaximumAttempts} attempts, with a length of at most {searchSpace.MaximumLength} and a depth of at most "
            + $"{searchSpace.MaximumDepth}.{(reason is null ? "" : $" There is none, because {reason}.")}");
    }

    /// <summary>Expands a position and everything below it, each part before the next, and gives every part a random share of the length.</summary>
    internal static bool TryExpandInOrder(ExpressionTreeBuilder builder, ExpressionTreeBuilder.Position position, IRandomNumberGenerator random, int maximumLength)
    {
        if (!builder.TryExpand(position, random, maximumSubtreeLength: maximumLength))
            return false;

        foreach (var child in position.TraverseChildren())
        {
            var (shortest, longest) = (child.MinimumLength, child.MaximumLength);
            var childLength = shortest == longest ? shortest : random.NextInt(shortest, longest, inclusiveHigh: true);
            if (!TryExpandInOrder(builder, child, random, childLength))
                return false;
        }

        return true;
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
    /// <returns>Whether there can be one.</returns>
    internal static bool RequireFormula(ValidationContext context, int? maximumDepth = null)
    {
        if (context.SearchSpace is not ExpressionTreeSearchSpace searchSpace)
            return true;

        var reason = searchSpace.FindMissingFormulaReason(maximumDepth ?? searchSpace.MaximumDepth);
        context.Require(reason is null, $"needs a search space with at least one formula, but {reason}");
        return reason is null;
    }

    /// <summary>Reports a search space that certainly has no formula in which all leaves have the same depth.</summary>
    /// <returns>Whether there can be one.</returns>
    internal static bool RequireFullFormula(ValidationContext context)
    {
        if (!RequireFormula(context))
            return false;
        if (context.SearchSpace is not ExpressionTreeSearchSpace { HasPlacementRestrictions: true, KnowsAllTypes: true } searchSpace)
            return true;

        var isPossible = searchSpace.GetRootPlacement().GetCandidateFullDepths().Any();
        context.Require(isPossible, "needs a search space with a formula whose leaves all have the same depth");
        return isPossible;
    }

    /// <summary>Reports a depth above that of the search space.</summary>
    internal static bool RequireDepth(ValidationContext context, IParameter parameter, int depth, ExpressionTreeSearchSpace searchSpace)
    {
        context.Require(depth <= searchSpace.MaximumDepth, parameter, $"must not exceed {searchSpace.MaximumDepth}, the maximum depth of the search space");
        return depth <= searchSpace.MaximumDepth;
    }

    /// <summary>Reports a depth above that of the deepest formula in which all leaves have the same depth, if it is known.</summary>
    internal static bool RequireFullDepth(ValidationContext context, IParameter parameter, int depth, ExpressionTreeSearchSpace searchSpace)
    {
        if (!searchSpace.KnowsAllTypes)
            return RequireDepth(context, parameter, depth, searchSpace);

        var feasible = FullTreeCreator.GetMaximumFeasibleDepth(searchSpace);
        context.Require(depth <= feasible, parameter, $"must not exceed {feasible}, the depth of the deepest full tree in the search space");
        return depth <= feasible;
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
