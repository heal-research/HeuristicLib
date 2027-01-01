using System.Buffers;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>
/// Creates target-length expression trees by expanding pending positions breadth-first.
/// </summary>
public sealed record BalancedTreeCreator
    : SingleCandidateCreator<ExpressionTree, ExpressionTreeSearchSpace>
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

    public override ExpressionTree CreateCandidate(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var requestedLength = RequestedLengthDistribution?.Sample(random);
        return Create(random, searchSpace, requestedLength, Irregularity);
    }

    public static ExpressionTree Create(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int? requestedLength = null, double irregularity = 0.0)
    {
        var root = CreateSubtree(random, searchSpace, searchSpace.MaximumLength, searchSpace.MaximumDepth, requestedLength, irregularity);

        return new ExpressionTree(root);
    }

    public static ExpressionNode CreateSubtree(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int maximumLength, int maximumDepth, int? requestedLength = null, double irregularity = 0.0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumLength, searchSpace.MaximumLength);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDepth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumDepth, searchSpace.MaximumDepth);

        var effectiveRequestedLength = requestedLength ?? random.NextInt(1, maximumLength, inclusiveHigh: true);
        if (effectiveRequestedLength <= 0 || effectiveRequestedLength > maximumLength)
            throw new ArgumentOutOfRangeException(nameof(requestedLength));

        const int stackLevelCapacity = 128;
        var initialCapacity = Math.Min(effectiveRequestedLength, stackLevelCapacity);
        using var builder = new ExpressionTreeBuilder(initialCapacity, usePool: true);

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
                            new ExpressionTreeBuilder.Position(builder, slotIndex), symbol, out var childCount);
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

            return builder.Build(random);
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
        ExpressionTreeBuilder builder, int slotIndex, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var terminal = searchSpace.SelectSymbol(0, random).CreateNode(random);
        builder.CompleteWithTerminal(slotIndex, terminal);
    }
}
