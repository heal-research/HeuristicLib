using System.Buffers;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>
/// Creates expression trees using Luke's Probabilistic Tree Creation 2 (PTC2) algorithm.
/// </summary>
/// <remarks>
/// Described as probabilistic tree creation 2 (PTC2) by Luke (2000), Two Fast Tree-Creation Algorithms for Genetic
/// Programming, IEEE Transactions on Evolutionary Computation 4(3).
/// </remarks>
public sealed record ProbabilisticTreeCreator
    : SingleCandidateCreator<ExpressionTree, ExpressionTreeSearchSpace>
{
    /// <summary>
    /// Gets the requested-length distribution, or <see langword="null"/> to sample uniformly
    /// from the search-space length range.
    /// </summary>
    public IDistribution<int>? RequestedLengthDistribution { get; init; }

    public static Parameter<ProbabilisticTreeCreator, IDistribution<int>?> RequestedLengthDistributionParameter { get; } =
        new(nameof(RequestedLengthDistribution), static creator => creator.RequestedLengthDistribution, static (creator, value) => creator with { RequestedLengthDistribution = value }) { IsNullable = true };

    public new static IReadOnlyList<IParameter> Parameters { get; } = [RequestedLengthDistributionParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <summary>
    /// Creates a tree whose requested length is sampled from <see cref="RequestedLengthDistribution"/>.
    /// When no distribution is supplied, the requested length is sampled uniformly from the search-space
    /// length range.
    /// </summary>
    public override ExpressionTree CreateCandidate(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var requestedLength = RequestedLengthDistribution?.Sample(random);
        return Create(random, searchSpace, requestedLength);
    }

    public static ExpressionTree Create(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int? requestedLength = null)
    {
        var root = CreateSubtree(random, searchSpace, searchSpace.MaximumLength, searchSpace.MaximumDepth, requestedLength);

        return new ExpressionTree(root);
    }

    public static ExpressionNode CreateSubtree(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, int maximumLength, int maximumDepth, int? requestedLength = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumLength, searchSpace.MaximumLength);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDepth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumDepth, searchSpace.MaximumDepth);

        var effectiveRequestedLength = requestedLength ?? random.NextInt(1, maximumLength, inclusiveHigh: true);
        if (effectiveRequestedLength <= 0 || effectiveRequestedLength > maximumLength)
            throw new ArgumentOutOfRangeException(nameof(requestedLength));

        if (effectiveRequestedLength == 1 || maximumDepth == 1 || !searchSpace.HasNonTerminalWithMaxArity(maximumLength - 1))
            return searchSpace.SelectSymbol(0, random).CreateNode(random);

        const int stackExtensionCapacity = 64;
        var initialCapacity = Math.Min(effectiveRequestedLength, 128);
        using var builder = new ExpressionTreeBuilder(initialCapacity, usePool: true);
        var rootSymbol = searchSpace.SelectSymbol(1, maximumLength - 1, random);
        var rootFirstChild = builder.ExpandRange(builder.Root, rootSymbol, out var rootChildCount);

        Span<ExtensionPoint> extensionPoints = stackalloc ExtensionPoint[stackExtensionCapacity];
        ExtensionPoint[]? rentedPoints = null;
        try
        {
            if (rootChildCount > extensionPoints.Length)
            {
                rentedPoints = ArrayPool<ExtensionPoint>.Shared.Rent(rootChildCount);
                extensionPoints = rentedPoints;
            }

            var extensionCount = 0;
            for (var i = 0; i < rootChildCount; i++)
                extensionPoints[extensionCount++] = new ExtensionPoint(rootFirstChild + i, Depth: 2);

            // Every open position will eventually become at least one terminal node.
            var projectedLength = 1 + extensionCount;
            while (extensionCount > 0 && projectedLength < effectiveRequestedLength)
            {
                var extension = TakeRandom(extensionPoints, ref extensionCount, random);
                var maximumArity = maximumLength - projectedLength;

                if (extension.Depth >= maximumDepth || !searchSpace.HasNonTerminalWithMaxArity(maximumArity))
                {
                    FillWithTerminal(builder, extension.SlotIndex, random, searchSpace);
                    continue;
                }

                var symbol = searchSpace.SelectSymbol(1, maximumArity, random);
                var firstChild = builder.ExpandRange(
                    new ExpressionTreeBuilder.Position(builder, extension.SlotIndex), symbol, out var childCount);
                projectedLength += childCount;
                var required = checked(extensionCount + childCount);
                if (required > extensionPoints.Length)
                {
                    var newCapacity = Math.Max(required, checked(extensionPoints.Length * 2));
                    var grown = ArrayPool<ExtensionPoint>.Shared.Rent(newCapacity);
                    extensionPoints[..extensionCount].CopyTo(grown);
                    if (rentedPoints is not null)
                        ArrayPool<ExtensionPoint>.Shared.Return(rentedPoints);
                    rentedPoints = grown;
                    extensionPoints = grown;
                }

                var childDepth = extension.Depth + 1;
                for (var i = 0; i < childCount; i++)
                    extensionPoints[extensionCount++] = new ExtensionPoint(firstChild + i, childDepth);
            }

            while (extensionCount > 0)
            {
                var extension = TakeRandom(extensionPoints, ref extensionCount, random);
                FillWithTerminal(builder, extension.SlotIndex, random, searchSpace);
            }

            return builder.Build(random);
        }
        finally
        {
            if (rentedPoints is not null)
                ArrayPool<ExtensionPoint>.Shared.Return(rentedPoints);
        }
    }

    private static void FillWithTerminal(
        ExpressionTreeBuilder builder, int slotIndex, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var terminal = searchSpace.SelectSymbol(0, random).CreateNode(random);
        builder.CompleteWithTerminal(slotIndex, terminal);
    }

    private static ExtensionPoint TakeRandom(Span<ExtensionPoint> extensionPoints, ref int count, IRandomNumberGenerator random)
    {
        var index = random.NextInt(count);
        var extension = extensionPoints[index];
        count--;
        extensionPoints[index] = extensionPoints[count];
        return extension;
    }

    private readonly record struct ExtensionPoint(int SlotIndex, int Depth);
}
