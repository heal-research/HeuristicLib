using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <remarks>
/// Described as the full method by Koza (1992), Genetic Programming: On the Programming of Computers by Means of
/// Natural Selection, MIT Press.
/// </remarks>
public sealed record FullTreeCreator
    : SingleCandidateCreator<ExpressionTree, ExpressionTreeSearchSpace>, ISubtreeCreator
{
    /// <summary>
    /// Gets the exact tree depth, or <see langword="null"/> to use the deepest one that is possible.
    /// An explicit depth must be positive and feasible within the search-space depth and length limits.
    /// </summary>
    public int? Depth { get; init; }

    public static Parameter<FullTreeCreator, int?> DepthParameter { get; } =
        new(nameof(Depth), static creator => creator.Depth, static (creator, value) => creator with { Depth = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [DepthParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(Depth is null or > 0, DepthParameter, "must be positive");
        if (Depth is int depth and > 0 && context.SearchSpace is ExpressionTreeSearchSpace searchSpace
            && FormulaCreation.RequireFullDepth(context, DepthParameter, depth, searchSpace)
            && searchSpace is { HasPlacementRestrictions: true, KnowsAllTypes: true })
        {
            context.Require(searchSpace.GetRootPlacement().GetCandidateFullDepths().Contains(depth), DepthParameter, "must be a depth at which all leaves can be");
        }

        FormulaCreation.RequireFullFormula(context);
    }

    public override ExpressionTree CreateCandidate(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        return Create(random, searchSpace, Depth);
    }

    public static ExpressionTree Create(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int? depth = null)
    {
        if (!searchSpace.HasPlacementRestrictions)
        {
            var effectiveDepth = depth ?? GetMaximumFeasibleDepth(searchSpace);
            var tree = CreateSubtreeAtDepth(random, searchSpace, searchSpace.MaximumLength, effectiveDepth);
            if (searchSpace.CanCalculate(tree.Root))
                return tree;
        }

        var creator = new FullTreeCreator { Depth = depth };
        return FormulaCreation.Create(searchSpace, placement => creator.TryCreateSubtree(random, placement, out var tree) ? tree : null);
    }

    /// <inheritdoc/>
    public bool TryCreateSubtree(IRandomNumberGenerator random, ExpressionPlacement placement, [NotNullWhen(true)] out ExpressionTree? subtree)
    {
        subtree = null;
        if (placement.MaximumLength < 1 || placement.MaximumDepth < 1)
            return false;

        if (!placement.HasRestrictions)
        {
            var depth = Depth ?? GetMaximumFeasibleDepth(placement.SearchSpace, placement.MaximumLength, placement.MaximumDepth);
            if (depth > placement.MaximumDepth || GetMinimumLength(placement.SearchSpace, depth) > placement.MaximumLength)
                return false;

            subtree = CreateSubtreeAtDepth(random, placement.SearchSpace, placement.MaximumLength, depth, placement.Destination?.Tree);
            return true;
        }

        var possibleDepth = placement.GetCandidateFullDepths().LastOrDefault(depth => Depth is null || depth == Depth);
        if (possibleDepth == 0)
            return false;

        var builder = placement.CreateBuilder(LeafDepth.Exactly(possibleDepth));
        return FormulaCreation.TryExpandInOrder(builder, builder.Root, random, placement.MaximumLength) && builder.TryBuild(out subtree);
    }

    /// <exception cref="ArgumentException">
    /// The search space has placement restrictions. Use <see cref="ExpressionPlacement.TryCreate"/> there.
    /// </exception>
    public static ExpressionTree CreateSubtreeAtDepth(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int maximumLength, int depth)
    {
        return CreateSubtreeAtDepth(random, searchSpace, maximumLength, depth, source: null);
    }

    private static ExpressionTree CreateSubtreeAtDepth(
        IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int maximumLength, int depth, ExpressionTree? source)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumLength, searchSpace.MaximumLength);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(depth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(depth, searchSpace.MaximumDepth);
        FormulaCreation.ThrowIfRestricted(searchSpace);

        var minimumLength = GetMinimumLength(searchSpace, depth);
        if (minimumLength > maximumLength)
            throw new ArgumentException($"A full tree of depth {depth} requires at least {minimumLength} nodes, but only {maximumLength} are available.", nameof(maximumLength));

        return ExpressionTree.FromNode(CreateNode(random, searchSpace, maximumLength, depth), random, source);
    }

    /// <summary>
    /// The depth of the deepest full tree that fits the depth and length limits of the search space. It is at least 1,
    /// also when the symbols allow only terminals or no full tree at all.
    /// </summary>
    public static int GetMaximumFeasibleDepth(ExpressionTreeSearchSpace searchSpace)
    {
        return searchSpace.HasPlacementRestrictions
            ? searchSpace.GetRootPlacement().GetCandidateFullDepths().LastOrDefault(defaultValue: 1)
            : GetMaximumFeasibleDepth(searchSpace, searchSpace.MaximumLength, searchSpace.MaximumDepth);
    }

    private static int GetMaximumFeasibleDepth(ExpressionTreeSearchSpace searchSpace, int maximumLength, int maximumDepth)
    {
        var depth = 1;
        while (depth < maximumDepth && GetMinimumLength(searchSpace, depth + 1) <= maximumLength)
            depth++;

        return depth;
    }

    private static ExpressionNode CreateNode(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int maximumLength, int depth)
    {
        if (depth == 1)
            return searchSpace.SelectSymbol(0, random).CreateNode(random);

        var minimumChildLength = GetMinimumLength(searchSpace, depth - 1);
        var maximumArity = (maximumLength - 1) / minimumChildLength;
        var symbol = searchSpace.SelectSymbol(1, maximumArity, random);
        var children = ImmutableArray.CreateBuilder<ExpressionNode>(symbol.Arity);
        var availableLength = maximumLength - 1;
        for (var i = 0; i < symbol.Arity; i++)
        {
            var remainingChildren = symbol.Arity - i - 1;
            var maximumChildLength = availableLength - remainingChildren * minimumChildLength;
            var childLength = maximumChildLength == minimumChildLength
                ? minimumChildLength
                : random.NextInt(minimumChildLength, maximumChildLength, inclusiveHigh: true);
            var child = CreateNode(random, searchSpace, childLength, depth - 1);
            children.Add(child);
            availableLength -= child.Length;
        }

        return symbol.CreateNode(random, children.MoveToImmutable());
    }

    private static int GetMinimumLength(ExpressionTreeSearchSpace searchSpace, int depth)
    {
        if (depth == 1)
            return 1;

        var minimumArity = searchSpace.Symbols
            .Where(symbol => symbol.Arity > 0)
            .Select(symbol => symbol.Arity)
            .DefaultIfEmpty(int.MaxValue)
            .Min();
        if (minimumArity == int.MaxValue)
            return int.MaxValue;

        var length = 1;
        for (var level = 1; level < depth; level++)
        {
            var nextLength = 1L + (long)minimumArity * length;
            if (nextLength > int.MaxValue)
                return int.MaxValue;

            length = (int)nextLength;
        }

        return length;
    }
}
