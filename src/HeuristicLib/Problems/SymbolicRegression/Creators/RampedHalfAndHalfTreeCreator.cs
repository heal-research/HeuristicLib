using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <remarks>
/// Described as ramped half-and-half by Koza (1992), Genetic Programming: On the Programming of Computers by Means of
/// Natural Selection, MIT Press.
/// </remarks>
public sealed record RampedHalfAndHalfTreeCreator
    : StatelessCreator<ExpressionTree, ExpressionTreeSearchSpace>
{
    /// <summary>
    /// Gets the first requested depth in the ramp. The expected value is positive and at most
    /// <see cref="MaximumDepth"/>.
    /// </summary>
    /// <remarks>
    /// Validation rejects other values. The default of two gives way to one in a search space that only holds single nodes. If
    /// not every depth is possible, the ramp only has the possible ones. If rules forbid one of them, the next one takes its place.
    /// </remarks>
    public int MinimumDepth { get; init; } = 2;

    /// <summary>
    /// Gets the last requested depth, or <see langword="null"/> to use the deepest Full-compatible search-space depth.
    /// An explicit depth range must be positive, ordered and feasible within the search-space depth and length limits. In a
    /// search space with <see cref="ExpressionTreeSearchSpace.HasPlacementRestrictions"/>, one possible depth in the range is enough.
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
        var isPossible = FormulaCreation.RequireFormula(context);
        context.Require(MinimumDepth > 0, MinimumDepthParameter, "must be positive");
        context.Require(MaximumDepth is null or > 0, MaximumDepthParameter, "must be positive");
        context.Require(MaximumDepth is null or <= 0 || MaximumDepth >= MinimumDepth, MaximumDepthParameter, $"must not be below the minimum depth {MinimumDepth}");
        if (!isPossible || context.SearchSpace is not ExpressionTreeSearchSpace searchSpace)
            return;

        if (MaximumDepth is int maximumDepth)
            FormulaCreation.RequireFullDepth(context, MaximumDepthParameter, maximumDepth, searchSpace);
        // The default minimum gives way to a search space that only holds single nodes.
        else if (MinimumDepth != 2)
            FormulaCreation.RequireFullDepth(context, MinimumDepthParameter, MinimumDepth, searchSpace);

        if (searchSpace.HasPlacementRestrictions)
            context.Require(FindPossibleDepths(searchSpace).Length > 0, "finds no depth in its range at which it can put all leaves");
    }

    public override IReadOnlyList<ExpressionTree> Create(int count, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        if (searchSpace.HasPlacementRestrictions)
            return CreateRestricted(count, random, searchSpace);

        var maximumDepth = MaximumDepth ?? FullTreeCreator.GetMaximumFeasibleDepth(searchSpace);
        // The minimum never exceeds the maximum, so the ramp has at least one depth. Validation accepts a larger minimum
        // only for the default, which gives way to a search space that only holds single nodes.
        var minimumDepth = Math.Min(MinimumDepth, maximumDepth);
        var depthCount = maximumDepth - minimumDepth + 1;

        var result = new ExpressionTree[count];
        for (var i = 0; i < count; i++)
            result[i] = Create(i, random.Fork(i), searchSpace, minimumDepth + i / 2 % depthCount);

        return result;
    }

    /// <summary>Uses only the depths at which all leaves can be, which need not follow each other.</summary>
    private ExpressionTree[] CreateRestricted(int count, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var ramp = FindPossibleDepths(searchSpace);
        if (ramp.Length == 0)
            throw new RetryableOperationException("No formula was found in which all leaves have the same depth and this depth lies in the range of the ramp.");

        // Nobody knows before which depths the rules forbid. One that never gave a formula is not worth another hundred attempts.
        var successful = new HashSet<(bool IsFull, int Depth)>();
        var useless = new HashSet<(bool IsFull, int Depth)>();
        var result = new ExpressionTree[count];
        for (var i = 0; i < count; i++)
        {
            var isFull = i % 2 == 0;
            var depths = Enumerable.Range(i / 2, ramp.Length).Select(step => ramp[step % ramp.Length]).Where(depth => !useless.Contains((isFull, depth)));
            result[i] = TryCreateAtFirst(depths, isFull, random.Fork(i)) ?? throw FormulaCreation.CreateFailure(searchSpace);
        }

        return result;

        ExpressionTree? TryCreateAtFirst(IEnumerable<int> depths, bool isFull, IRandomNumberGenerator ownRandom)
        {
            foreach (var depth in depths)
            {
                if (TryCreateRestricted(isFull, ownRandom, searchSpace, depth) is ExpressionTree tree)
                {
                    successful.Add((isFull, depth));
                    return tree;
                }

                if (!successful.Contains((isFull, depth)))
                    useless.Add((isFull, depth));
            }

            return null;
        }
    }

    /// <summary>Returns the depths of the ramp at which all leaves can be.</summary>
    private int[] FindPossibleDepths(ExpressionTreeSearchSpace searchSpace)
    {
        var possible = searchSpace.GetRootPlacement().GetCandidateFullDepths(MaximumDepth ?? int.MaxValue).ToArray();
        var ramp = possible.Where(depth => depth >= MinimumDepth).ToArray();
        return ramp.Length == 0 && MinimumDepth == 2 && MaximumDepth is null ? possible : ramp;
    }

    private static ExpressionTree? TryCreateRestricted(bool isFull, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int depth)
    {
        ISubtreeCreator creator = isFull ? new FullTreeCreator { Depth = depth } : new GrowTreeCreator { MaximumDepth = depth };
        return FormulaCreation.TryCreate(searchSpace, placement => creator.TryCreateSubtree(random, placement, out var tree) ? tree : null);
    }

    private static ExpressionTree Create(int index, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int depth)
    {
        return index % 2 == 0
            ? FullTreeCreator.Create(random, searchSpace, depth)
            : GrowTreeCreator.Create(random, searchSpace, depth);
    }
}
