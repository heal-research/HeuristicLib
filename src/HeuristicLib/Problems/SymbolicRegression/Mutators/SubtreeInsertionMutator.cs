using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Puts a part of a formula into a new operation and creates the other inputs of this operation.</summary>
/// <remarks>
/// <para>The part keeps everything, also the values of its parameters. <see cref="ChildPromotionMutator"/> does the opposite.</para>
/// <para>
/// Usually the part becomes a child of the new operation. Only if no operation fits like this, it goes one level deeper, and
/// so on. The search for a place stops after 200 operations, so it can miss a possible one in a search space with many rules.
/// If it finds nothing for any part, the result is the parent.
/// </para>
/// </remarks>
public sealed record SubtreeInsertionMutator
    : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
{
    private const int MaximumOperationCount = 200;
    private const int MaximumCompletionCount = 10;

    /// <summary>Gets how the mutation chooses the part.</summary>
    public IExpressionPointSelector PointSelection { get; init; } = SymbolicRegression.PointSelection.Uniform;

    public static Parameter<SubtreeInsertionMutator, IExpressionPointSelector> PointSelectionParameter { get; } =
        new(nameof(PointSelection), static mutator => mutator.PointSelection, static (mutator, value) => mutator with { PointSelection = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PointSelectionParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override ExpressionTree MutateCandidate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        return Mutate(parent, random, searchSpace, PointSelection);
    }

    /// <summary>Puts one part of the formula into a new operation.</summary>
    /// <param name="parent">The formula to change.</param>
    /// <param name="random">Draws the part, the operation and its other inputs.</param>
    /// <param name="searchSpace">The search space, to which the result belongs.</param>
    /// <param name="pointSelection">
    /// Chooses among the parts that leave room for an operation above them, or <see langword="null"/> for a uniform choice. If
    /// no operation fits to one, it chooses again among the others.
    /// </param>
    /// <returns>The changed formula, or <paramref name="parent"/> if nothing was found.</returns>
    public static ExpressionTree Mutate(
        ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, IExpressionPointSelector? pointSelection = null)
    {
        var selector = pointSelection ?? SymbolicRegression.PointSelection.Uniform;
        var parts = parent.RootPoint.TraversePreOrder()
            .Where(point => parent.Length < searchSpace.MaximumLength && point.Depth + point.Node.Depth < searchSpace.MaximumDepth)
            .ToList();
        while (parts.Count > 0)
        {
            var part = SymbolicRegression.PointSelection.SelectPoint(selector, random, parts, destination: null);
            var placement = searchSpace.GetPlacement(part);
            if (TryInsert(placement, part.ToExpression(), random, searchSpace, out var inserted) && placement.TryReplace(inserted, out var child))
                return child;

            parts.Remove(part);
        }

        return parent;
    }

    private static bool TryInsert(
        ExpressionPlacement placement, ExpressionTree part, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, [NotNullWhen(true)] out ExpressionTree? inserted)
    {
        inserted = null;
        var remainingOperations = MaximumOperationCount;
        Symbol[] operations = [.. searchSpace.Symbols.Where(symbol => symbol.Arity > 0)];

        // If there is no operation for the first new level, there is none for the whole part. Each level needs another node.
        var first = placement.CreateBuilder();
        var hasOperation = first.GetAllowedSymbols(first.Root).Any(symbol => symbol.Arity > 0);
        var maximumLevelCount = hasOperation ? Math.Min(placement.MaximumDepth - part.Depth, placement.MaximumLength - part.Length) : 0;
        for (var levelCount = 1; levelCount <= maximumLevelCount && remainingOperations > 0; levelCount++)
        {
            for (var i = 0; i < MaximumCompletionCount; i++)
            {
                var builder = placement.CreateBuilder();
                var previousOperations = remainingOperations;
                if (!TryExpandAbove(builder, builder.Root, levelCount))
                {
                    // Without any operation at the first level, more levels do not help.
                    if (remainingOperations == previousOperations)
                        return false;

                    break;
                }

                if (TryComplete(builder, random) && builder.TryBuild(out inserted))
                    return true;
            }
        }

        return false;

        // Puts the part below a position, with a number of new operations above it.
        bool TryExpandAbove(ExpressionTreeBuilder builder, ExpressionTreeBuilder.Position position, int levelCount)
        {
            if (levelCount == 0)
                return builder.TryAttach(position, part);
            if (remainingOperations == 0)
                return false;

            var isFound = false;
            builder.TryExpand(position, random, allowedSymbols: operations, tryContinue: () =>
            {
                remainingOperations--;
                isFound = position.TraverseChildren().OrderBy(_ => random.NextDouble()).Any(child => TryExpandAbove(builder, child, levelCount - 1));

                // Without any operation left, this ends the draw as well. Nobody uses the builder after that.
                return isFound || remainingOperations == 0;
            });
            return isFound;
        }
    }

    /// <summary>Creates everything that is still missing, each part with a random share of the length.</summary>
    private static bool TryComplete(ExpressionTreeBuilder builder, IRandomNumberGenerator random)
    {
        while (builder.Pending.Count > 0)
        {
            var position = builder.Pending[0];
            var (shortest, longest) = (position.MinimumLength, position.MaximumLength);
            var length = shortest == longest ? shortest : random.NextInt(shortest, longest, inclusiveHigh: true);
            if (!builder.TryExpand(position, random, maximumSubtreeLength: length))
                return false;
        }

        return true;
    }
}
