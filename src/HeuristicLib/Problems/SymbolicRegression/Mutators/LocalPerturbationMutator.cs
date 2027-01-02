using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

public abstract record LocalPerturbationTargetSelection
{
    internal abstract IReadOnlyList<ExpressionPoint> Select(IReadOnlyList<ExpressionPoint> eligiblePoints, IRandomNumberGenerator random);
}

public sealed record OneLocalPerturbationTarget : LocalPerturbationTargetSelection
{
    internal override IReadOnlyList<ExpressionPoint> Select(IReadOnlyList<ExpressionPoint> eligiblePoints, IRandomNumberGenerator random) =>
        [eligiblePoints[random.NextInt(eligiblePoints.Count)]];
}

public sealed record AllLocalPerturbationTargets : LocalPerturbationTargetSelection
{
    internal override IReadOnlyList<ExpressionPoint> Select(IReadOnlyList<ExpressionPoint> eligiblePoints, IRandomNumberGenerator random) =>
        eligiblePoints;
}

public sealed record EachLocalPerturbationTarget : LocalPerturbationTargetSelection
{
    public EachLocalPerturbationTarget(double probability)
    {
        Probability = probability;
    }

    /// <summary>Gets the probability of selecting each eligible point independently. The expected value is in <c>[0, 1]</c>.</summary>
    /// <remarks>
    /// The value is used as a threshold against a random draw in <c>[0, 1)</c> and is retained as configured. A value
    /// at or below zero, negative infinity and <see cref="double.NaN"/> select no point; a value at or above one and
    /// positive infinity select every point.
    /// </remarks>
    public double Probability { get; init; }

    internal override IReadOnlyList<ExpressionPoint> Select(IReadOnlyList<ExpressionPoint> eligiblePoints, IRandomNumberGenerator random) =>
        eligiblePoints.Where(_ => random.NextDouble() < Probability).ToArray();
}

public static class LocalPerturbationTargets
{
    public static LocalPerturbationTargetSelection One { get; } = new OneLocalPerturbationTarget();
    public static LocalPerturbationTargetSelection All { get; } = new AllLocalPerturbationTargets();
    public static LocalPerturbationTargetSelection Each(double probability) => new EachLocalPerturbationTarget(probability);
}

public sealed record LocalPerturbationMutator
    : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
{
    /// <summary>Gets the policy that selects which eligible points are perturbed.</summary>
    public LocalPerturbationTargetSelection TargetSelection { get; init; } = LocalPerturbationTargets.One;

    public static Parameter<LocalPerturbationMutator, LocalPerturbationTargetSelection> TargetSelectionParameter { get; } =
        new(nameof(TargetSelection), static mutator => mutator.TargetSelection, static (mutator, value) => mutator with { TargetSelection = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [TargetSelectionParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public LocalPerturbationMutator()
    {
    }

    public LocalPerturbationMutator(LocalPerturbationTargetSelection targetSelection)
    {
        TargetSelection = targetSelection;
    }

    public LocalPerturbationMutator(double eachProbability)
        : this(LocalPerturbationTargets.Each(eachProbability))
    {
    }

    public override ExpressionTree MutateCandidate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        return Mutate(parent, random, TargetSelection, searchSpace);
    }

    /// <summary>Perturbs the occurrences that <paramref name="targetSelection"/> selects among those a mutation can change.</summary>
    /// <param name="parent">The expression to change.</param>
    /// <param name="random">Draws the occurrences and the changes.</param>
    /// <param name="targetSelection">Selects the occurrences.</param>
    /// <param name="searchSpace"><inheritdoc cref="Mutate(ExpressionTree, IRandomNumberGenerator, IReadOnlyList{ExpressionPoint}, ExpressionTreeSearchSpace?)" path="/param[@name='searchSpace']"/></param>
    public static ExpressionTree Mutate(ExpressionTree parent, IRandomNumberGenerator random, LocalPerturbationTargetSelection targetSelection, ExpressionTreeSearchSpace? searchSpace = null)
    {
        var eligiblePoints = parent.FindLocallyPerturbablePoints().ToArray();
        return eligiblePoints.Length == 0 ? parent : Mutate(parent, random, targetSelection.Select(eligiblePoints, random), searchSpace);
    }

    /// <summary>Perturbs the given occurrences, in this order, by the rules of their symbols.</summary>
    /// <param name="parent">The expression to change.</param>
    /// <param name="random">Draws the changes.</param>
    /// <param name="points">
    /// Occurrences of <paramref name="parent"/>, of which one may lie inside another. A repeated point and a further
    /// occurrence of the same shared parameter or function count once. An occurrence that has nothing to perturb stays as it is.
    /// </param>
    /// <param name="searchSpace">
    /// The search space, to which the result belongs, or <see langword="null"/> to change data without regard to their types.
    /// </param>
    /// <returns>The changed expression, or <paramref name="parent"/> itself if nothing changes.</returns>
    /// <exception cref="ArgumentException">A point belongs to another expression.</exception>
    public static ExpressionTree Mutate(ExpressionTree parent, IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> points, ExpressionTreeSearchSpace? searchSpace = null)
    {
        if (points.Any(point => !ReferenceEquals(point.Tree, parent)))
            throw new ArgumentException("An expression point belongs to a different tree.", nameof(points));

        var changedNodes = new List<(ExpressionPoint, ExpressionNode)>(points.Count);
        var sharedValues = new List<(ExpressionParameter, double)>();
        var isRestricted = searchSpace?.HasPlacementRestrictions == true;
        List<int>? typedPositions = null;
        foreach (var point in points.DistinctBy(GetTarget))
        {
            var symbol = point.Node.Symbol;
            if (!symbol.SharedDeclarations.IsEmpty)
            {
                foreach (var shared in symbol.SharedDeclarations)
                {
                    var name = shared.ParameterName!;
                    if (shared.TryPerturbNumber(parent.SharedParameters.GetValue(name), random, out var value))
                        sharedValues.Add((parent.GetParameter(name), value));
                }
            }
            else if (isRestricted && TypeTable.HasTypedData(symbol))
            {
                (typedPositions ??= []).Add(point.GetPosition());
            }
            else if (symbol.TryPerturb(point.Node, random, out var perturbed) && !point.Node.Equals(perturbed))
            {
                changedNodes.Add((point, perturbed));
            }
        }

        // The entries belong to the parent. The nodes do not depend on the shared values, so they can follow.
        var changed = parent.WithNumbers(sharedValues).WithNodeData(changedNodes);

        // Such a change can decide about the next one, so they follow each other. The positions stay the same.
        foreach (var position in typedPositions ?? [])
        {
            if (searchSpace!.GetPlacement(changed.GetPoint(position)).TryPerturb(random, out var child))
                changed = child;
        }

        return searchSpace is null || (searchSpace.CanCalculate(changed.Root) && searchSpace.HasAllowedStructure(changed)) ? changed : parent;
    }

    // All occurrences of what shares its parameters are one target. Any other target is a position in the expression.
    private static (string? SharedName, int Position) GetTarget(ExpressionPoint point)
    {
        return point.Node.Symbol.FirstSharedName is string name ? (name, -1) : (null, point.GetPosition());
    }
}
