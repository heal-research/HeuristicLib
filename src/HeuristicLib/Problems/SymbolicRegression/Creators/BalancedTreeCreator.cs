using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>
/// Creates target-length expression trees by expanding pending positions breadth-first.
/// </summary>
public sealed record BalancedTreeCreator
    : SingleCandidateCreator<ExpressionTree, ExpressionTreeSearchSpace>, ISubtreeCreator
{
    /// <summary>
    /// Gets the probability of allowing terminals before breadth-first expansion reaches
    /// the requested length. Zero produces the most regular shape. The expected value is in <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>
    /// The value is used as a threshold against a random draw in <c>[0, 1)</c> and is retained as configured. A value
    /// at or below zero, negative infinity and <see cref="double.NaN"/> never allow an early terminal; a value at or
    /// above one and positive infinity always do.
    /// </remarks>
    public double Irregularity { get; init; }

    /// <summary>
    /// Gets the requested-length distribution, or <see langword="null"/> to sample uniformly
    /// from the search-space length range.
    /// </summary>
    public IDistribution<int>? RequestedLengthDistribution { get; init; }

    public static Parameter<BalancedTreeCreator, double> IrregularityParameter { get; } =
        new(nameof(Irregularity), static creator => creator.Irregularity, static (creator, value) => creator with { Irregularity = value });

    public static Parameter<BalancedTreeCreator, IDistribution<int>?> RequestedLengthDistributionParameter { get; } =
        new(nameof(RequestedLengthDistribution), static creator => creator.RequestedLengthDistribution, static (creator, value) => creator with { RequestedLengthDistribution = value }) { IsNullable = true };

    public new static IReadOnlyList<IParameter> Parameters { get; } = [IrregularityParameter, RequestedLengthDistributionParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        FormulaCreation.RequireFormula(context);
    }

    public override ExpressionTree CreateCandidate(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var requestedLength = RequestedLengthDistribution?.Sample(random);
        return Create(random, searchSpace, requestedLength, Irregularity);
    }

    public static ExpressionTree Create(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int? requestedLength = null, double irregularity = 0.0)
    {
        if (!searchSpace.HasPlacementRestrictions)
        {
            var tree = CreateSubtree(random, searchSpace, searchSpace.MaximumLength, searchSpace.MaximumDepth, requestedLength, irregularity);
            if (searchSpace.CanCalculate(tree.Root))
                return tree;
        }

        FormulaCreation.ThrowIfInvalidLength(requestedLength, searchSpace.MaximumLength);
        return FormulaCreation.Create(searchSpace, placement => TryCreateSubtree(random, placement, requestedLength, irregularity, out var tree) ? tree : null);
    }

    /// <inheritdoc/>
    /// <remarks>A drawn length that the place does not allow becomes the nearest one that it allows.</remarks>
    public bool TryCreateSubtree(IRandomNumberGenerator random, ExpressionPlacement placement, [NotNullWhen(true)] out ExpressionTree? subtree)
    {
        int? requestedLength = RequestedLengthDistribution is null ? null : Math.Clamp(RequestedLengthDistribution.Sample(random), 1, Math.Max(placement.MaximumLength, 1));
        return TryCreateSubtree(random, placement, requestedLength, Irregularity, out subtree);
    }

    private static bool TryCreateSubtree(
        IRandomNumberGenerator random, ExpressionPlacement placement, int? requestedLength, double irregularity, [NotNullWhen(true)] out ExpressionTree? subtree)
    {
        subtree = null;
        if (placement.MaximumLength < 1 || placement.MaximumDepth < 1)
            return false;

        if (!placement.HasRestrictions)
        {
            subtree = CreateSubtree(random, placement.SearchSpace, placement.MaximumLength, placement.MaximumDepth, requestedLength, irregularity, placement.Destination?.Tree);
            return true;
        }

        var length = requestedLength ?? random.NextInt(1, placement.MaximumLength, inclusiveHigh: true);
        var builder = placement.CreateBuilder(targetLength: length);
        List<ExpressionTreeBuilder.Position> currentLevel = [builder.Root];
        List<ExpressionTreeBuilder.Position> nextLevel = [];
        while (currentLevel.Count > 0)
        {
            var position = FormulaCreation.TakeRandom(currentLevel, random);
            var preference = ExpansionPreference.Shortest;
            if (builder.ProjectedMinimumLength < length)
            {
                var hasOtherPosition = currentLevel.Count + nextLevel.Count > 0;
                var allowTerminal = irregularity > 0.0 && hasOtherPosition && random.NextDouble() < irregularity;
                preference = allowTerminal ? ExpansionPreference.Any : ExpansionPreference.Operation;
            }

            if (!builder.TryExpand(position, random, preference))
                return false;

            nextLevel.AddRange(position.TraverseChildren());
            if (currentLevel.Count == 0)
                (currentLevel, nextLevel) = (nextLevel, currentLevel);
        }

        return builder.TryBuild(out subtree);
    }

    /// <exception cref="ArgumentException">
    /// The search space has placement restrictions. Use <see cref="ExpressionPlacement.TryCreate"/> there.
    /// </exception>
    public static ExpressionTree CreateSubtree(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int maximumLength, int maximumDepth, int? requestedLength = null, double irregularity = 0.0)
    {
        return CreateSubtree(random, searchSpace, maximumLength, maximumDepth, requestedLength, irregularity, source: null);
    }

    private static ExpressionTree CreateSubtree(
        IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int maximumLength, int maximumDepth, int? requestedLength, double irregularity,
        ExpressionTree? source)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumLength, searchSpace.MaximumLength);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDepth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumDepth, searchSpace.MaximumDepth);

        FormulaCreation.ThrowIfRestricted(searchSpace);
        FormulaCreation.ThrowIfInvalidLength(requestedLength, maximumLength);

        var effectiveRequestedLength = requestedLength ?? random.NextInt(1, maximumLength, inclusiveHigh: true);

        const int stackLevelCapacity = 128;
        var initialCapacity = Math.Min(effectiveRequestedLength, stackLevelCapacity);
        using var builder = new ExpressionSlots(initialCapacity);

        Span<int> currentLevel = stackalloc int[stackLevelCapacity];
        Span<int> nextLevel = stackalloc int[stackLevelCapacity];
        int[]? rentedCurrent = null;
        int[]? rentedNext = null;
        try
        {
            currentLevel[0] = 0;
            var currentCount = 1;
            var nextCount = 0;
            var depth = 1;

            // Pending positions already account for one terminal in the eventual tree.
            var projectedLength = 1;
            while (currentCount > 0)
            {
                var slotIndex = TakeRandom(currentLevel, ref currentCount, random);
                var maximumArity = maximumLength - projectedLength;

                if (projectedLength >= effectiveRequestedLength
                    || depth >= maximumDepth
                    || !searchSpace.HasNonTerminalWithMaxArity(maximumArity))
                {
                    FillWithTerminal(builder, slotIndex, random, searchSpace);
                }
                else
                {
                    var hasOtherExpandablePosition = currentCount > 0 || (depth + 1 < maximumDepth && nextCount > 0);
                    var allowTerminal = irregularity > 0.0 && hasOtherExpandablePosition && random.NextDouble() < irregularity;
                    var symbol = searchSpace.SelectSymbol(allowTerminal ? 0 : 1, maximumArity, random);

                    if (symbol.Arity == 0)
                    {
                        builder.CompleteWithTerminal(slotIndex, symbol.CreateNode(random));
                    }
                    else
                    {
                        var firstChild = builder.ExpandRange(
                            new ExpressionSlots.Position(builder, slotIndex), symbol, out var childCount);
                        projectedLength += childCount;
                        var required = checked(nextCount + childCount);
                        if (required > nextLevel.Length)
                        {
                            var newCapacity = Math.Max(required, checked(nextLevel.Length * 2));
                            var grown = ArrayPool<int>.Shared.Rent(newCapacity);
                            nextLevel[..nextCount].CopyTo(grown);
                            if (rentedNext is not null)
                                ArrayPool<int>.Shared.Return(rentedNext);
                            rentedNext = grown;
                            nextLevel = grown;
                        }

                        for (var i = 0; i < childCount; i++)
                            nextLevel[nextCount++] = firstChild + i;
                    }
                }

                if (currentCount != 0)
                    continue;

                var tempSpan = currentLevel;
                currentLevel = nextLevel;
                nextLevel = tempSpan;
                (rentedCurrent, rentedNext) = (rentedNext, rentedCurrent);
                currentCount = nextCount;
                nextCount = 0;
                depth++;
            }

            return builder.Build(random, source);
        }
        finally
        {
            if (rentedCurrent is not null)
                ArrayPool<int>.Shared.Return(rentedCurrent);
            if (rentedNext is not null)
                ArrayPool<int>.Shared.Return(rentedNext);
        }
    }

    private static int TakeRandom(Span<int> positions, ref int count, IRandomNumberGenerator random)
    {
        var index = random.NextInt(count);
        var position = positions[index];
        count--;
        positions[index] = positions[count];
        return position;
    }

    private static void FillWithTerminal(
        ExpressionSlots builder, int slotIndex, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var terminal = searchSpace.SelectSymbol(0, random).CreateNode(random);
        builder.CompleteWithTerminal(slotIndex, terminal);
    }
}
