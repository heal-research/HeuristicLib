namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Chooses a place by one preference after the other, and then uniformly or with an own selector.</summary>
/// <remarks>
/// Each preference keeps the candidates that it ranks highest. The next one only sees those. A chain is immutable, so every
/// method returns a new one.
/// </remarks>
public sealed record PointSelection : IExpressionPointSelector
{
    // Validation reaches the preferences and the final selector only through these.
    private static readonly IReadOnlyList<IParameter> parameters =
    [
        new Parameter<PointSelection, ValueArray<IExpressionPointPreference>>(
            nameof(Preferences), static selection => selection.Preferences, static (selection, value) => new(value, selection.FinalSelector)),
        new Parameter<PointSelection, IExpressionPointSelector?>(
            nameof(FinalSelector), static selection => selection.FinalSelector, static (selection, value) => new(selection.Preferences, value)) { IsNullable = true }
    ];

    private ValueArray<IExpressionPointPreference> Preferences { get; }

    private IExpressionPointSelector? FinalSelector { get; }

    private PointSelection(ValueArray<IExpressionPointPreference> preferences, IExpressionPointSelector? finalSelector = null)
    {
        Preferences = preferences;
        FinalSelector = finalSelector;
    }

    /// <summary>Gives every candidate the same chance.</summary>
    public static PointSelection Uniform { get; } = new([]);

    /// <summary>
    /// Draws once whether it prefers an operation or a leaf, and then chooses uniformly among these. If there are none, it
    /// takes one of the others.
    /// </summary>
    /// <param name="probability">
    /// The probability of an operation, usually in <c>[0, 1]</c>. It is compared with a random number in <c>[0, 1)</c> and is
    /// not checked. So 0, a negative number and <see cref="double.NaN"/> never prefer an operation, and 1 or more always do.
    /// </param>
    public static PointSelection PreferInternalNodes(double probability) => Prefer(new InternalNodePreference(probability));

    /// <summary>Starts a chain with a preference.</summary>
    public static PointSelection Prefer(IExpressionPointPreference preference) => new([preference]);

    /// <summary>Adds a preference that decides among those candidates that the earlier ones leave.</summary>
    /// <remarks>It comes before the final choice, also if <see cref="ThenSelectWith"/> was called first.</remarks>
    public PointSelection ThenPrefer(IExpressionPointPreference preference) => new([.. Preferences, preference], FinalSelector);

    /// <summary>Replaces the final uniform choice.</summary>
    public PointSelection ThenSelectWith(IExpressionPointSelector selector) => new(Preferences, selector);

    IReadOnlyList<IParameter> IConfigurationNode.GetParameters() => parameters;

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">There are no candidates.</exception>
    /// <exception cref="InvalidOperationException">The own selector returned a position outside of its list.</exception>
    public int Select(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination)
    {
        if (candidates.Count == 0)
            throw new ArgumentException("There must be at least one candidate.", nameof(candidates));

        List<int> positions = [.. Enumerable.Range(0, candidates.Count)];
        var remaining = candidates;
        foreach (var preference in Preferences)
        {
            var priorities = new int[remaining.Count];
#pragma warning disable HLib0008 // A preference only draws numbers, so two of them never repeat each other.
            preference.Rank(random, remaining, destination, priorities);
#pragma warning restore HLib0008
            var best = priorities.Max();
            positions = [.. positions.Where((_, index) => priorities[index] == best)];
            remaining = [.. positions.Select(position => candidates[position])];
        }

        if (FinalSelector is not null)
            return positions[SelectValid(FinalSelector, random, remaining, destination)];

        return positions.Count == 1 ? positions[0] : positions[random.NextInt(positions.Count)];
    }

    /// <summary>Chooses among all places of a formula.</summary>
    internal static ExpressionPoint SelectPoint(IExpressionPointSelector selector, IRandomNumberGenerator random, ExpressionTree tree)
    {
        if (!IsSimple(selector, out var internalNodeProbability))
            return SelectPoint(selector, random, [.. tree.RootPoint.TraversePreOrder()], destination: null);
        if (internalNodeProbability is null)
            return tree.GetPoint(random.NextInt(tree.Length));

        // Every formula has a leaf, so one of the two attempts finds something.
        var prefersOperation = random.NextDouble() < internalNodeProbability.Value;
        return FindPoint(tree, random, prefersOperation) ?? FindPoint(tree, random, !prefersOperation)!;
    }

    /// <summary>Lets any selector choose and checks its answer.</summary>
    internal static ExpressionPoint SelectPoint(
        IExpressionPointSelector selector, IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination)
    {
        return candidates[SelectValid(selector, random, candidates, destination)];
    }

    /// <summary>Recognizes the choices for which an operator needs no list of candidates.</summary>
    /// <param name="selector">The selector.</param>
    /// <param name="internalNodeProbability">
    /// The probability of <see cref="PreferInternalNodes"/>, or <see langword="null"/> for <see cref="Uniform"/>.
    /// </param>
    internal static bool IsSimple(IExpressionPointSelector selector, out double? internalNodeProbability)
    {
        internalNodeProbability = null;
        if (selector is not PointSelection { FinalSelector: null, Preferences: var preferences } || preferences.Count > 1)
            return false;
        if (preferences.IsEmpty)
            return true;

        internalNodeProbability = (preferences[0] as InternalNodePreference)?.Probability;
        return internalNodeProbability is not null;
    }

    /// <summary>Chooses uniformly among all operations or all leaves in one pass and without a list.</summary>
    private static ExpressionPoint? FindPoint(ExpressionTree tree, IRandomNumberGenerator random, bool isOperation)
    {
        ExpressionPoint? selected = null;
        var count = 0;
        foreach (var point in tree.RootPoint.TraversePreOrder())
        {
            if (point.Node.Arity > 0 != isOperation)
                continue;

            count++;
            if (count == 1 || random.NextInt(count) == 0)
                selected = point;
        }

        return selected;
    }

    private static int SelectValid(
        IExpressionPointSelector selector, IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination)
    {
        var position = selector.Select(random, candidates, destination);
        if (position < 0 || position >= candidates.Count)
            throw new InvalidOperationException($"The selector '{selector}' returned the position {position}, but there are {candidates.Count} candidates.");

        return position;
    }

    private sealed record InternalNodePreference(double Probability) : IExpressionPointPreference
    {
        private static readonly IReadOnlyList<IParameter> parameters =
        [
            new Parameter<InternalNodePreference, double>(
                nameof(Probability), static preference => preference.Probability, static (preference, value) => preference with { Probability = value })
        ];

        IReadOnlyList<IParameter> IConfigurationNode.GetParameters() => parameters;

        public void Rank(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination, Span<int> priorities)
        {
            var prefersOperation = random.NextDouble() < Probability;
            for (var i = 0; i < priorities.Length; i++)
                priorities[i] = candidates[i].Node.Arity > 0 == prefersOperation ? 1 : 0;
        }
    }
}
