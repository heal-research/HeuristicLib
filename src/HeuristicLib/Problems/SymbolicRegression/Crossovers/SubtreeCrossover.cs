using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <remarks>
/// Described as crossover by Koza (1992), Genetic Programming: On the Programming of Computers by Means of Natural
/// Selection, MIT Press, and now usually called subtree crossover.
/// </remarks>
public sealed record SubtreeCrossover
    : SingleCandidateCrossover<ExpressionTree, ExpressionTreeSearchSpace>
{
    /// <summary>
    /// Gets the probability of selecting an internal node before selecting uniformly within that category.
    /// A value of <see langword="null"/> selects uniformly among all eligible nodes. The expected value is in
    /// <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>
    /// A non-null value is used as a threshold against a random draw in <c>[0, 1)</c> and is retained as configured.
    /// A value at or below zero, negative infinity and <see cref="double.NaN"/> never select an internal node; a value
    /// at or above one and positive infinity always do.
    /// </remarks>
    public double? InternalNodeProbability { get; init; }

    public static Parameter<SubtreeCrossover, double?> InternalNodeProbabilityParameter { get; } =
        new(nameof(InternalNodeProbability), static crossover => crossover.InternalNodeProbability, static (crossover, value) => crossover with { InternalNodeProbability = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [InternalNodeProbabilityParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override ExpressionTree CrossParents(Parents<ExpressionTree> parents, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, searchSpace, InternalNodeProbability);

    public static ExpressionTree Cross(ExpressionTree parent1, ExpressionTree parent2, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, double? internalNodeProbability = null)
    {
        var destination = SelectDestination(parent1, random, internalNodeProbability);
        if (searchSpace.HasPlacementRestrictions)
            return CrossRestricted(parent1, parent2, destination, random, searchSpace, internalNodeProbability);

        var selectedDonor = SelectDonor(parent1, parent2, destination, random, searchSpace, internalNodeProbability);

        if (selectedDonor is null)
            return parent1;

        var child = parent1.Replace(destination, selectedDonor, parent2);
        return searchSpace.CanCalculate(child.Root) ? child : parent1;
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
            if (placement.TryReplace(donor, out var child))
                return child;
        }

        return parent1;
    }

    private static ExpressionPoint SelectDestination(ExpressionTree parent, IRandomNumberGenerator random, double? internalNodeProbability)
    {
        if (internalNodeProbability is null)
            return parent.GetPoint(random.NextInt(parent.Length));

        var selectInternalNode = random.NextDouble() < internalNodeProbability.Value;
        return SelectPoint(parent.RootPoint.TraversePreOrder(), selectInternalNode, random)
            ?? SelectPoint(parent.RootPoint.TraversePreOrder(), !selectInternalNode, random)
            ?? throw new InvalidOperationException("The parent expression does not contain a selectable point.");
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

    private static ExpressionPoint? SelectPoint(IEnumerable<ExpressionPoint> points, bool internalNode, IRandomNumberGenerator random)
    {
        ExpressionPoint? selectedPoint = null;
        var candidateCount = 0;

        foreach (var point in points)
        {
            if ((point.Node.Arity > 0) != internalNode)
                continue;

            candidateCount++;
            if (candidateCount > 1 && random.NextInt(candidateCount) != 0)
                continue;

            selectedPoint = point;
        }

        return selectedPoint;
    }
}
