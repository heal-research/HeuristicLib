using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <remarks>
/// Described as crossover by Koza (1992), Genetic Programming: On the Programming of Computers by Means of Natural
/// Selection, MIT Press, and now usually called subtree crossover.
/// </remarks>
public sealed record SubtreeCrossover
    : SingleCandidateCrossover<ExpressionTree, ExpressionTreeSearchSpace>
{
    /// <summary>Gets how the crossover chooses the place in the first parent.</summary>
    public IExpressionPointSelector DestinationSelection { get; init; } = PointSelection.Uniform;

    /// <summary>Gets how the crossover chooses the part of the second parent. It only sees the parts that fit to the place.</summary>
    public IExpressionPointSelector DonorSelection { get; init; } = PointSelection.Uniform;

    public static Parameter<SubtreeCrossover, IExpressionPointSelector> DestinationSelectionParameter { get; } =
        new(nameof(DestinationSelection), static crossover => crossover.DestinationSelection, static (crossover, value) => crossover with { DestinationSelection = value });

    public static Parameter<SubtreeCrossover, IExpressionPointSelector> DonorSelectionParameter { get; } =
        new(nameof(DonorSelection), static crossover => crossover.DonorSelection, static (crossover, value) => crossover with { DonorSelection = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [DestinationSelectionParameter, DonorSelectionParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override ExpressionTree CrossParents(Parents<ExpressionTree> parents, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        return Cross(parents.Parent1, parents.Parent2, random, searchSpace, DestinationSelection, DonorSelection);
    }

    /// <summary>Replaces a part of the first parent by one of the second.</summary>
    /// <param name="parent1">The formula to change.</param>
    /// <param name="parent2">The formula that gives the new part.</param>
    /// <param name="random">Draws the places.</param>
    /// <param name="searchSpace">The search space, to which the result belongs.</param>
    /// <param name="destinationSelection">Chooses the place in <paramref name="parent1"/>, or <see langword="null"/> for a uniform choice.</param>
    /// <param name="donorSelection">Chooses among the fitting parts of <paramref name="parent2"/>, or <see langword="null"/> for a uniform choice.</param>
    /// <returns>The changed formula, or <paramref name="parent1"/> if no part fits to the chosen place.</returns>
    public static ExpressionTree Cross(
        ExpressionTree parent1, ExpressionTree parent2, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace,
        IExpressionPointSelector? destinationSelection = null, IExpressionPointSelector? donorSelection = null)
    {
        var destination = PointSelection.SelectPoint(destinationSelection ?? PointSelection.Uniform, random, parent1);
        donorSelection ??= PointSelection.Uniform;
        if (!PointSelection.IsSimple(donorSelection, out var internalNodeProbability))
            return CrossFittingParts(parent1, parent2, destination, random, searchSpace, donorSelection);
        if (searchSpace.HasPlacementRestrictions)
            return CrossRestricted(parent1, parent2, destination, random, searchSpace, internalNodeProbability);

        var selectedDonor = SelectDonor(parent1, parent2, destination, random, searchSpace, internalNodeProbability);

        if (selectedDonor is null)
            return parent1;

        var child = parent1.Replace(destination, selectedDonor, parent2);
        return searchSpace.CanCalculate(child.Root) ? child : parent1;
    }

    private static ExpressionTree CrossFittingParts(
        ExpressionTree parent1, ExpressionTree parent2, ExpressionPoint destination, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace,
        IExpressionPointSelector donorSelection)
    {
        var placement = searchSpace.GetPlacement(destination);
        ExpressionPoint[] donors = [.. placement.FindFittingParts(parent2).Where(placement.Allows)];
        if (donors.Length == 0)
            return parent1;

        var donor = PointSelection.SelectPoint(donorSelection, random, donors, destination);
        return placement.TryReplace(donor, out var child) ? child : parent1;
    }

    private static ExpressionTree CrossRestricted(
        ExpressionTree parent1, ExpressionTree parent2, ExpressionPoint destination, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, double? internalNodeProbability)
    {
        var placement = searchSpace.GetPlacement(destination);
        bool? prefersInternalNode = internalNodeProbability is null ? null : random.NextDouble() < internalNodeProbability.Value;
        var donors = placement.FindFittingParts(parent2)
            .OrderBy(donor => prefersInternalNode is not null && donor.Node.Arity > 0 != prefersInternalNode)
            .ThenBy(_ => random.NextDouble());

        // The first one almost always fits.
        foreach (var donor in donors)
        {
            if (placement.TryReplaceByFittingPart(donor, out var child))
                return child;
        }

        return parent1;
    }

    private static ExpressionNode? SelectDonor(ExpressionTree parent1, ExpressionTree parent2, ExpressionPoint destination, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, double? internalNodeProbability)
    {
        if (internalNodeProbability is null)
            return SelectDonor(parent1, parent2, destination, random, searchSpace, internalNode: null);

        var selectInternalNode = random.NextDouble() < internalNodeProbability.Value;
        return SelectDonor(parent1, parent2, destination, random, searchSpace, selectInternalNode)
            ?? SelectDonor(parent1, parent2, destination, random, searchSpace, !selectInternalNode);
    }

    private static ExpressionNode? SelectDonor(ExpressionTree parent1, ExpressionTree parent2, ExpressionPoint destination, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, bool? internalNode)
    {
        // Hoisted because the eligibility test runs once per node on each of the two walks, and these do not change.
        var lengthWithoutDestination = parent1.Length - destination.Node.Length;
        var destinationDepth = destination.Depth;
        var maximumLength = searchSpace.MaximumLength;
        var maximumDepth = searchSpace.MaximumDepth;

        if (parent2.Depth > ExpressionNode.MaximumRecursionDepth)
        {
            var eligible = Array.FindAll(parent2.Root.ListPreOrder(), IsEligible);
            return eligible.Length <= 1 ? eligible.FirstOrDefault() : eligible[random.NextInt(eligible.Length)];
        }

        var eligibleCount = CountEligible(parent2.Root);
        if (eligibleCount == 0)
            return null;

        // A single eligible donor is not a choice, so it costs no randomness.
        var selectedIndex = eligibleCount == 1 ? 0 : random.NextInt(eligibleCount);
        return FindEligible(parent2.Root, ref selectedIndex);

        int CountEligible(ExpressionNode donor)
        {
            var count = IsEligible(donor) ? 1 : 0;
            for (var i = 0; i < donor.Arity; i++)
                count += CountEligible(donor.GetChild(i));

            return count;
        }

        ExpressionNode? FindEligible(ExpressionNode donor, ref int remaining)
        {
            if (IsEligible(donor) && remaining-- == 0)
                return donor;

            for (var i = 0; i < donor.Arity; i++)
            {
                var found = FindEligible(donor.GetChild(i), ref remaining);
                if (found is not null)
                    return found;
            }

            return null;
        }

        bool IsEligible(ExpressionNode donor)
        {
            if (internalNode is not null && (donor.Arity > 0) != internalNode.Value)
                return false;

            return lengthWithoutDestination + donor.Length <= maximumLength
                   && destinationDepth + donor.Depth <= maximumDepth;
        }
    }
}
