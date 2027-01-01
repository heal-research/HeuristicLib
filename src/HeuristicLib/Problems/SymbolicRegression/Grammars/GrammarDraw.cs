namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Draws the steps of a grammar that fit to one position, each at most once.</summary>
/// <remarks>
/// It first chooses evenly among the categories that the position wants and that can be completed. Then it chooses by the
/// weights of the productions, and continues in the same way if a production only names another category. If the caller
/// cannot use a step, the next one comes from the same category until nothing is left there. So the other steps have the
/// same shares as if the useless one had never been there.
/// </remarks>
internal sealed class GrammarDraw
{
    private readonly GrammarTable table;
    private readonly int[] limits;
    private readonly List<int> remaining;
    private readonly ImmutableArray<ImmutableArray<int>> lengths;

    // From the category in which the draw has started to the one that it has reached.
    private readonly Stack<int> path = [];

    // What the category in which the draw has started allows, for each step and each category.
    private readonly bool[] isPossibleStep;
    private readonly bool[] isPossibleCategory;

    /// <param name="table">The states of the grammar.</param>
    /// <param name="limits">The largest length for each state that the position wants. It is not positive for the others.</param>
    /// <param name="steps">The steps to choose from. Each must fit to the limits.</param>
    /// <param name="lengths">For each of these steps, the length of the shortest part for each of its states.</param>
    internal GrammarDraw(GrammarTable table, int[] limits, IReadOnlyList<int> steps, ImmutableArray<ImmutableArray<int>> lengths)
    {
        this.table = table;
        this.limits = limits;
        this.lengths = lengths;
        remaining = [.. steps];
        isPossibleStep = new bool[steps.Count > 1 ? table.Grammar.Steps.Length : 0];
        isPossibleCategory = new bool[steps.Count > 1 ? table.Grammar.CategoryCount : 0];
    }

    internal bool TryDraw(IRandomNumberGenerator random, out int step)
    {
        if (remaining.Count <= 1)
        {
            // Nothing is left to choose.
            step = remaining.Count == 1 ? remaining[0] : -1;
            return remaining.Remove(step);
        }

        if (path.Count > 0)
            FindPossibleCategories();

        while (true)
        {
            if (path.Count == 0)
                Start(random);

            var possible = FindPossibleChoices(path.Peek());
            if (possible.Count == 0)
            {
                path.Pop();
                continue;
            }

            var choice = Choose(possible, random);
            if (choice.NamedCategory is int named)
            {
                path.Push(named);
                continue;
            }

            step = choice.Step!.Value;
            remaining.Remove(step);
            isPossibleStep[step] = false;
            return true;
        }
    }

    private List<GrammarChoice> FindPossibleChoices(int category)
    {
        var possible = new List<GrammarChoice>();
        foreach (var choice in table.Grammar.Choices[category])
        {
            if (choice.Step is int step ? isPossibleStep[step] : isPossibleCategory[choice.NamedCategory!.Value])
                possible.Add(choice);
        }

        return possible;
    }

    private static GrammarChoice Choose(List<GrammarChoice> possible, IRandomNumberGenerator random)
    {
        if (possible.Count == 1)
            return possible[0];

        var weight = possible[0].Weight;
        return possible.TrueForAll(choice => choice.Weight.CompareTo(weight) == 0)
            ? possible[random.NextInt(possible.Count)]
            : possible[new WeightedIndexSampler(possible.Count, [.. possible.Select(choice => choice.Weight)]).Sample(random)];
    }

    private void Start(IRandomNumberGenerator random)
    {
        var wanted = new List<int>();
        for (var state = 0; state < limits.Length; state++)
        {
            if (limits[state] > 0 && table.GetCategory(state) is var category && !wanted.Contains(category))
                wanted.Add(category);
        }

        if (wanted.Count > 1)
        {
            wanted = wanted.FindAll(category =>
            {
                StartAt(category);
                return isPossibleCategory[category];
            });
        }

        var start = wanted.Count == 1 ? wanted[0] : wanted[random.NextInt(wanted.Count)];
        StartAt(start);
        path.Push(start);
    }

    /// <summary>Finds what a category allows. Names change neither the type nor the limit of a part.</summary>
    private void StartAt(int category)
    {
        foreach (var step in remaining)
        {
            isPossibleStep[step] = false;
            var firstState = table.GetFirstState(step);
            for (var i = 0; i < lengths[step].Length; i++)
                isPossibleStep[step] |= table.FindState(category, table.Types[firstState + i]) is int wanted && lengths[step][i] <= limits[wanted];
        }

        FindPossibleCategories();
    }

    private void FindPossibleCategories()
    {
        Array.Clear(isPossibleCategory);
        foreach (var step in remaining)
            isPossibleCategory[table.Grammar.Steps[step].Category] |= isPossibleStep[step];
        foreach (var (category, named) in table.Grammar.Names)
            isPossibleCategory[category] |= isPossibleCategory[named];
    }
}
