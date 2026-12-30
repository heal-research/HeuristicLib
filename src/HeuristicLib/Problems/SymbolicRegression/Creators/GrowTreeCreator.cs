using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <remarks>
/// Described as the grow method by Koza (1992), Genetic Programming: On the Programming of Computers by Means of
/// Natural Selection, MIT Press.
/// </remarks>
public sealed record GrowTreeCreator
    : SingleCandidateCreator<ExpressionTree, ExpressionTreeSearchSpace>
{
    /// <summary>
    /// Gets the maximum tree depth, or <see langword="null"/> to use the search-space maximum.
    /// An explicit maximum must be positive and must not exceed the search-space depth limit.
    /// </summary>
    public int? MaximumDepth { get; init; }

    public static Parameter<GrowTreeCreator, int?> MaximumDepthParameter { get; } =
        new(nameof(MaximumDepth), static creator => creator.MaximumDepth, static (creator, value) => creator with { MaximumDepth = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [MaximumDepthParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(MaximumDepth is null or > 0, MaximumDepthParameter, "must be positive");
        if (MaximumDepth is not null && context.SearchSpace is ExpressionTreeSearchSpace searchSpace)
            context.Require(MaximumDepth <= searchSpace.MaximumDepth, MaximumDepthParameter, $"must not exceed {searchSpace.MaximumDepth}, the maximum depth of the search space");
    }

    public override ExpressionTree CreateCandidate(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        return Create(random, searchSpace, MaximumDepth);
    }

    public static ExpressionTree Create(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int? maximumDepth = null)
    {
        var effectiveMaximumDepth = maximumDepth ?? searchSpace.MaximumDepth;
        return CreateSubtree(random, searchSpace, searchSpace.MaximumLength, effectiveMaximumDepth);
    }

    /// <param name="random">Draws the shape, the symbols and the data of their occurrences.</param>
    /// <param name="searchSpace">The search space whose symbols the subtree uses.</param>
    /// <param name="maximumLength">The length the subtree must not exceed.</param>
    /// <param name="maximumDepth">The depth the subtree must not exceed.</param>
    /// <param name="source">The expression whose values named parameters reuse, or <see langword="null"/> to start them as declared.</param>
    public static ExpressionTree CreateSubtree(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int maximumLength, int maximumDepth, ExpressionTree? source = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumLength, searchSpace.MaximumLength);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDepth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumDepth, searchSpace.MaximumDepth);

        return ExpressionTree.FromNode(CreateNode(random, searchSpace, maximumLength, maximumDepth), random, source);
    }

    private static ExpressionNode CreateNode(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int maximumLength, int maximumDepth)
    {
        var maximumArity = maximumDepth == 1 ? 0 : maximumLength - 1;
        var symbol = searchSpace.SelectSymbol(0, maximumArity, random);
        if (symbol.Arity == 0)
            return symbol.CreateNode(random);

        var children = ImmutableArray.CreateBuilder<ExpressionNode>(symbol.Arity);
        var availableLength = maximumLength - 1;
        for (var i = 0; i < symbol.Arity; i++)
        {
            var remainingChildren = symbol.Arity - i - 1;
            var maximumChildLength = availableLength - remainingChildren;
            var childLength = maximumChildLength == 1
                ? 1
                : random.NextInt(1, maximumChildLength, inclusiveHigh: true);
            var child = CreateNode(random, searchSpace, childLength, maximumDepth - 1);
            children.Add(child);
            availableLength -= child.Length;
        }

        return symbol.CreateNode(random, children.MoveToImmutable());
    }
}
