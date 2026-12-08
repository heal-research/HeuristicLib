using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.SymbolicExpressions;

/// <remarks>
/// Described as ramped half-and-half by Koza (1992), Genetic Programming: On the Programming of Computers by Means of
/// Natural Selection, MIT Press.
/// </remarks>
public sealed record RampedHalfAndHalfTreeCreator
    : StatelessCreator<ExpressionTree, ExpressionTreeSearchSpace>
{
    /// <summary>Gets the first requested depth in the ramp.</summary>
    public int MinimumDepth { get; init; } = 2;

    /// <summary>
    /// Gets the last requested depth, or <see langword="null"/> to use the deepest Full-compatible search-space depth.
    /// An explicit depth range must be positive, ordered and feasible within the search-space depth and length limits.
    /// </summary>
    public int? MaximumDepth { get; init; }

    public static Parameter<RampedHalfAndHalfTreeCreator, int> MinimumDepthParameter { get; } =
        new(nameof(MinimumDepth), static creator => creator.MinimumDepth, static (creator, value) => creator with { MinimumDepth = value });

    public static Parameter<RampedHalfAndHalfTreeCreator, int?> MaximumDepthParameter { get; } =
        new(nameof(MaximumDepth), static creator => creator.MaximumDepth, static (creator, value) => creator with { MaximumDepth = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MinimumDepthParameter, MaximumDepthParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(MinimumDepth > 0, MinimumDepthParameter, "must be positive");
        context.Require(MaximumDepth is null or > 0, MaximumDepthParameter, "must be positive");
        context.Require(MaximumDepth is null or <= 0 || MaximumDepth >= MinimumDepth, MaximumDepthParameter, $"must not be below the minimum depth {MinimumDepth}");
        if (context.SearchSpace is not ExpressionTreeSearchSpace searchSpace)
            return;

        var feasible = FullTreeCreation.GetMaximumFeasibleDepth(searchSpace);
        if (MaximumDepth is not null)
            context.Require(MaximumDepth <= feasible, MaximumDepthParameter, $"must not exceed {feasible}, the depth of the deepest full tree in the search space");
        // The default minimum gives way to a search space that only holds single nodes.
        else if (MinimumDepth != 2)
            context.Require(MinimumDepth <= feasible, MinimumDepthParameter, $"must not exceed {feasible}, the depth of the deepest full tree in the search space");
    }

    public override IReadOnlyList<ExpressionTree> Create(int count, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        if (MinimumDepth <= 0)
            throw new InvalidOperationException("The configured minimum depth must be positive.");
        if (MaximumDepth is <= 0)
            throw new InvalidOperationException("The configured maximum depth must be positive.");
        if (MaximumDepth is int configuredMaximumDepth && configuredMaximumDepth < MinimumDepth)
            throw new InvalidOperationException("The configured maximum depth must be greater than or equal to the minimum depth.");

        var maximumFeasibleDepth = FullTreeCreation.GetMaximumFeasibleDepth(searchSpace);
        var maximumDepth = MaximumDepth ?? maximumFeasibleDepth;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumDepth, maximumFeasibleDepth);

        var minimumDepth = MinimumDepth;
        if (minimumDepth > maximumDepth)
        {
            if (MinimumDepth == 2 && MaximumDepth is null && maximumDepth == 1)
                minimumDepth = 1;
            else
                throw new ArgumentException($"The configured minimum depth {minimumDepth} exceeds the maximum feasible depth {maximumDepth}.", nameof(searchSpace));
        }

        var depthCount = maximumDepth - minimumDepth + 1;

        var result = new ExpressionTree[count];
        for (var i = 0; i < count; i++)
            result[i] = Create(i, random.Fork(i), searchSpace, minimumDepth, depthCount);

        return result;
    }

    private static ExpressionTree Create(int index, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int minimumDepth, int depthCount)
    {
        var depth = minimumDepth + index / 2 % depthCount;
        var root = index % 2 == 0
            ? FullTreeCreation.CreateSubtreeAtDepth(random, searchSpace, searchSpace.MaximumLength, depth)
            : GrowTreeCreation.CreateSubtree(random, searchSpace, searchSpace.MaximumLength, depth);

        return new ExpressionTree(root);
    }
}
