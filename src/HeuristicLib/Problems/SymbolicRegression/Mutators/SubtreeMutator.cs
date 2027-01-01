using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <remarks>
/// Described as mutation by Koza (1992), Genetic Programming: On the Programming of Computers by Means of Natural
/// Selection, MIT Press, and now usually called subtree mutation.
/// </remarks>
public sealed record SubtreeMutator
    : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
{
    /// <summary>Gets the creator of the new parts. It gets the length and the depth that the place leaves.</summary>
    public ISubtreeCreator Creator { get; init; } = new GrowTreeCreator();

    /// <summary>Gets how the mutation chooses the place of the new part.</summary>
    public IExpressionPointSelector PointSelection { get; init; } = SymbolicRegression.PointSelection.Uniform;

    public static Parameter<SubtreeMutator, ISubtreeCreator> CreatorParameter { get; } =
        new(nameof(Creator), static mutator => mutator.Creator, static (mutator, value) => mutator with { Creator = value })
        {
            // A part can be possible where a whole formula is not.
            ChildSearchSpace = static (_, _) => null
        };

    public static Parameter<SubtreeMutator, IExpressionPointSelector> PointSelectionParameter { get; } =
        new(nameof(PointSelection), static mutator => mutator.PointSelection, static (mutator, value) => mutator with { PointSelection = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [CreatorParameter, PointSelectionParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override ExpressionTree MutateCandidate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        return Mutate(parent, random, searchSpace, Creator, PointSelection);
    }

    /// <summary>Replaces the part at one occurrence by a new one.</summary>
    /// <param name="parent">The formula to change.</param>
    /// <param name="random">Draws the occurrence and the new part.</param>
    /// <param name="searchSpace">The search space, to which the result belongs.</param>
    /// <param name="creator">The creator of the new part, or <see langword="null"/> for a <see cref="GrowTreeCreator"/>.</param>
    /// <param name="pointSelection">Chooses the occurrence, or <see langword="null"/> for a uniform choice.</param>
    /// <returns>The changed formula, or <paramref name="parent"/> if the creator found nothing that fits.</returns>
    public static ExpressionTree Mutate(
        ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, ISubtreeCreator? creator = null,
        IExpressionPointSelector? pointSelection = null)
    {
        var point = SymbolicRegression.PointSelection.SelectPoint(pointSelection ?? SymbolicRegression.PointSelection.Uniform, random, parent);
        if (searchSpace.HasPlacementRestrictions || creator is not (null or GrowTreeCreator { MaximumDepth: null }))
        {
            var placement = searchSpace.GetPlacement(point);
            return placement.TryCreate(random, creator ?? new GrowTreeCreator(), out var subtree) && placement.TryReplace(subtree, out var child) ? child : parent;
        }

        // The usual case needs no placement.
        var unchangedLength = parent.Length - point.Node.Length;
        var maximumSubtreeLength = searchSpace.MaximumLength - unchangedLength;
        var maximumSubtreeDepth = searchSpace.MaximumDepth - point.Depth;
        var replacement = GrowTreeCreator.CreateSubtree(random, searchSpace, maximumSubtreeLength, maximumSubtreeDepth, parent);

        var changed = parent.Replace(point, replacement);
        return searchSpace.CanCalculate(changed.Root) ? changed : parent;
    }
}
