namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>One way in which a symbol can calculate: the types of its children and of its result.</summary>
/// <param name="Result">The type of the result, by its position in a list of types.</param>
/// <param name="Children">The types of the children in the same way.</param>
internal readonly record struct TypeCombination(int Result, ValueArray<int> Children);

/// <summary>Finds the types of the children with which one node can calculate.</summary>
/// <remarks>
/// It chooses the type of one child after the other. Every choice first removes the types of the other children that no
/// longer fit, so a choice that leads nowhere is found at once.
/// </remarks>
internal sealed class TypeCombinationSearch
{
    // Creators read the combinations at every step.
    private const int MaximumCount = 1 << 12;

    // Bounds the time if very few of many types fit together. Two children with 256 types each need half of it.
    private const int MaximumCallCount = 1 << 17;
    private const int MaximumDrawCallCount = 1 << 15;

    private readonly TypeInference inference;
    private readonly ExpressionNode node;
    private readonly IReadOnlyList<ExpressionType> types;
    private readonly int[][] candidates;
    private readonly int[] chosen;

    // A child without a type is open.
    private readonly InferredValue[] children;
    private int callCount;

    /// <param name="inference">Finds the results.</param>
    /// <param name="node">The node. Its own children do not matter.</param>
    /// <param name="types">The types.</param>
    /// <param name="candidates">The positions of the possible types of each child.</param>
    internal TypeCombinationSearch(TypeInference inference, ExpressionNode node, IReadOnlyList<ExpressionType> types, int[][] candidates)
    {
        this.inference = inference;
        this.node = node;
        this.types = types;
        chosen = new int[node.Arity];
        children = new InferredValue[node.Arity];

        // Simple types come first, so that numbers are found also if there are too many arrays.
        this.candidates = RemoveMisfits([.. candidates.Select(fitting => fitting.OrderBy(type => types[type].Shape.Rank).ToArray())], firstChild: 0);
    }

    /// <summary>Returns all combinations, or a selection if there are too many.</summary>
    /// <param name="firstNew">The position of the first new type. Others come from <paramref name="known"/>.</param>
    /// <param name="known">The combinations that an earlier search with fewer types has returned.</param>
    /// <param name="isComplete">Whether there are no others, if this also held for <paramref name="known"/>.</param>
    /// <remarks>
    /// A selection has every type of result that the search has found, and in particular those of <paramref name="known"/>.
    /// The rest is drawn, so that every type of a child has a chance.
    /// </remarks>
    internal IReadOnlyList<(ExpressionType Result, ValueArray<int> Children)> Find(
        int firstNew, IReadOnlyList<(ExpressionType Result, ValueArray<int> Children)> known, out bool isComplete)
    {
        var found = known.ToList();
        isComplete = TryFindAll(firstNew, found) && found.Count <= MaximumCount;
        if (isComplete)
            return found;

        // All results in turn, each first with its simplest combination.
        var byResult = found
            .GroupBy(combination => combination.Result)
            .SelectMany(group => group.Index())
            .OrderBy(entry => entry.Index)
            .Select(entry => entry.Item)
            .ToArray();
        return [.. byResult.Take(MaximumCount / 2).Concat(Draw()).Concat(byResult).Distinct().Take(MaximumCount)];
    }

    /// <summary>Lists the combinations with a new type, until there are no others or it takes too long.</summary>
    private bool TryFindAll(int firstNew, List<(ExpressionType, ValueArray<int>)> found)
    {
        var isInTime = TryAdd(child: 0, candidates, hasNew: firstNew == 0);
        Array.Clear(children);
        return isInTime;

        bool TryAdd(int child, int[][] remaining, bool hasNew)
        {
            if (child == children.Length)
            {
                if (TryInfer(out var type))
                    found.Add((type!.Value, [.. chosen]));
                return true;
            }

            foreach (var candidate in remaining[child])
            {
                if (callCount >= MaximumCallCount)
                    return false;

                var isNew = hasNew || candidate >= firstNew;
                if (!isNew && child == children.Length - 1)
                    continue;

                Choose(child, candidate);
                var others = RemoveMisfits(remaining, child + 1);
                if (Array.TrueForAll(others, fitting => fitting.Length > 0) && !TryAdd(child + 1, others, isNew))
                    return false;
            }

            children[child] = default;
            return true;
        }
    }

    /// <summary>Draws combinations, of which some can be equal. Every type of a child has a chance.</summary>
    private IEnumerable<(ExpressionType Result, ValueArray<int> Children)> Draw()
    {
        // A fixed seed, so that equal search spaces find the same.
        var random = RandomNumberGenerator.Create(0);
        int[][] shuffled = [.. candidates.Select(fitting => fitting.OrderBy(_ => random.NextDouble()).ToArray())];
        callCount = 0;
        for (var i = 0; i < MaximumCount && callCount < MaximumDrawCallCount; i++)
        {
            ExpressionType? type = null;
            var hasAll = Enumerable.Range(0, children.Length).All(child => TryDraw(child, out type));
            Array.Clear(children);
            if (hasAll)
                yield return (type!.Value, [.. chosen]);
        }

        // Starts at a random type and takes the next one that fits to the children before.
        bool TryDraw(int child, out ExpressionType? type)
        {
            var fitting = shuffled[child];
            var start = fitting.Length == 0 ? 0 : random.NextInt(fitting.Length);
            for (var i = 0; i < fitting.Length; i++)
            {
                Choose(child, fitting[(start + i) % fitting.Length]);
                if (TryInfer(out type))
                    return true;
            }

            type = null;
            return false;
        }
    }

    /// <summary>Removes the types that do not fit to the chosen children while all others are open.</summary>
    private int[][] RemoveMisfits(int[][] remaining, int firstChild)
    {
        // The last child is tried with every type anyway.
        if (firstChild >= children.Length - 1)
            return remaining;

        int[][] fitting = [.. remaining];
        for (var child = firstChild; child < children.Length; child++)
        {
            fitting[child] = Array.FindAll(remaining[child], candidate =>
            {
                Choose(child, candidate);
                return TryInfer(out _);
            });
            children[child] = default;
        }

        return fitting;
    }

    private void Choose(int child, int candidate)
    {
        chosen[child] = candidate;
        children[child] = new InferredValue(types[candidate]);
    }

    private bool TryInfer(out ExpressionType? type)
    {
        callCount++;
        var fits = inference.TryInfer(node, children, out var result);
        type = result.Type;
        return fits;
    }
}
