using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Replaces one operation by one of its children.</summary>
/// <remarks>
/// It never makes a formula longer. If no child can replace its operation, the result is the parent.
/// <see cref="SubtreeInsertionMutator"/> does the opposite.
/// </remarks>
public sealed record ChildPromotionMutator
    : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
{
    /// <summary>Gets how the mutation chooses the operation.</summary>
    public IExpressionPointSelector PointSelection { get; init; } = SymbolicRegression.PointSelection.Uniform;

    public static Parameter<ChildPromotionMutator, IExpressionPointSelector> PointSelectionParameter { get; } =
        new(nameof(PointSelection), static mutator => mutator.PointSelection, static (mutator, value) => mutator with { PointSelection = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PointSelectionParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override ExpressionTree MutateCandidate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        return Mutate(parent, random, searchSpace, PointSelection);
    }

    /// <summary>Replaces one operation by one of its children, which it draws uniformly among those that fit.</summary>
    /// <param name="parent">The formula to change.</param>
    /// <param name="random">Draws the operation and the child.</param>
    /// <param name="searchSpace">The search space, to which the result belongs.</param>
    /// <param name="pointSelection">
    /// Chooses among the operations, or <see langword="null"/> for a uniform choice. If no child of one fits, it chooses again
    /// among the others.
    /// </param>
    /// <returns>The changed formula, or <paramref name="parent"/> if there is no such operation.</returns>
    public static ExpressionTree Mutate(
        ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, IExpressionPointSelector? pointSelection = null)
    {
        var selector = pointSelection ?? SymbolicRegression.PointSelection.Uniform;
        var operations = parent.RootPoint.TraversePreOrder().Where(point => point.Node.Arity > 0).ToList();
        while (operations.Count > 0)
        {
            var operation = SymbolicRegression.PointSelection.SelectPoint(selector, random, operations, destination: null);
            var placement = searchSpace.GetPlacement(operation);
            ExpressionPoint[] children = [.. operation.TraverseChildren().Where(placement.Allows)];
            if (children.Length > 0 && placement.TryReplace(children[random.NextInt(children.Length)], out var child))
                return child;

            operations.Remove(operation);
        }

        return parent;
    }
}
