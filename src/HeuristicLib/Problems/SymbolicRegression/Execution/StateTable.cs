using System.Runtime.InteropServices;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>What the parts of a formula can be, and how symbols combine them.</summary>
/// <remarks>
/// A state is what a part needs to fit: its type, and with a grammar also its category. A choice is what a position can
/// become: a symbol, and with a grammar a step of a production. Each choice has combinations of states for the children and
/// the result. They belong together, so choosing one child can rule out combinations for the others.
/// </remarks>
internal abstract class StateTable
{
    internal const int Impossible = int.MaxValue;

    // Several threads use the table of a search space.
    private readonly Lock levelLock = new();
    private readonly List<LengthLevel> levels = [];
    private readonly List<LengthLevel> exactLevels = [];
    private LengthLevel? noLengths;

    /// <summary>Gets the type of each state.</summary>
    internal abstract IReadOnlyList<ExpressionType> Types { get; }

    /// <summary>Gets each type once. Only states with categories can share a type.</summary>
    internal virtual IReadOnlyList<ExpressionType> DistinctTypes => Types;

    /// <summary>Gets the combinations for each choice.</summary>
    internal abstract ImmutableArray<ImmutableArray<TypeCombination>> Combinations { get; }

    /// <summary>Whether the table has everything, so that nothing else is possible.</summary>
    internal abstract bool IsComplete { get; }

    /// <summary>Gets the pairs of states of which each part with the second one also has the first one. Pairs that lead to others follow them.</summary>
    internal virtual ImmutableArray<(int State, int Named)> Names => [];

    internal abstract Symbol GetSymbol(int choice);

    /// <summary>Returns the first state of the results of a choice. <see cref="LengthLevel.ByChoice"/> starts there.</summary>
    internal virtual int GetFirstState(int choice) => 0;

    /// <summary>Returns the number of states from the first one that the results of a choice can have.</summary>
    internal virtual int GetStateCount(int choice) => Types.Count;

    /// <summary>Returns the length of the shortest formula for every state and choice within a depth.</summary>
    /// <param name="depth">The largest allowed depth, where a single terminal has depth 1. Zero allows nothing.</param>
    /// <param name="isExact">Whether every leaf must have exactly this depth.</param>
    internal LengthLevel GetLengths(int depth, bool isExact)
    {
        lock (levelLock)
        {
            if (depth <= 0)
                return noLengths ??= LengthLevel.CreateEmpty(this);

            var known = isExact ? exactLevels : levels;
            while (known.Count < depth && !(isExact ? IsEmpty(known) : HasSameLengths(known)))
                known.Add(LengthLevel.Create(this, known.Count == 0 ? null : known[^1], isExact));

            return known[Math.Min(depth, known.Count) - 1];
        }
    }

    /// <summary>Makes each state at least as short as those that it names.</summary>
    internal void AddNamedLengths(Span<int> lengths)
    {
        foreach (var (state, named) in Names)
            lengths[state] = Math.Min(lengths[state], lengths[named]);
    }

    /// <summary>Allows each state wherever one that names it is allowed, with the same length.</summary>
    internal void AddNamedLimits(Span<int> limits)
    {
        for (var i = Names.Length - 1; i >= 0; i--)
        {
            var (state, named) = Names[i];
            limits[named] = Math.Max(limits[named], limits[state]);
        }
    }

    // The children of a formula in which all leaves have the same depth are such formulas too, with one level less.
    private static bool IsEmpty(List<LengthLevel> known) => known.Count > 0 && known[^1].ByState.All(length => length == Impossible);

    // A larger depth only helps as long as it makes a formula shorter that can be a child.
    private static bool HasSameLengths(List<LengthLevel> known)
    {
        return known.Count > 1 && known[^1].ByState.AsSpan().SequenceEqual(known[^2].ByState.AsSpan());
    }
}

/// <summary>The lengths of the shortest formulas within one depth. <see cref="StateTable.Impossible"/> means that there is none.</summary>
/// <param name="ByState">The length for each state.</param>
/// <param name="ByChoice">For each choice, the length for each of its states if the choice stands at the root.</param>
internal sealed record LengthLevel(ImmutableArray<int> ByState, ImmutableArray<ImmutableArray<int>> ByChoice)
{
    internal static LengthLevel CreateEmpty(StateTable table)
    {
        return new LengthLevel(
            [.. Enumerable.Repeat(StateTable.Impossible, table.Types.Count)],
            [.. table.Combinations.Select((_, choice) => Enumerable.Repeat(StateTable.Impossible, table.GetStateCount(choice)).ToImmutableArray())]);
    }

    /// <param name="table">The states and their combinations.</param>
    /// <param name="previous">The level for the children, or <see langword="null"/> for a single terminal.</param>
    /// <param name="isExact">Whether every leaf must have exactly the depth of the level.</param>
    internal static LengthLevel Create(StateTable table, LengthLevel? previous, bool isExact)
    {
        var byState = new int[table.Types.Count];
        Array.Fill(byState, StateTable.Impossible);
        var byChoice = ImmutableArray.CreateBuilder<ImmutableArray<int>>(table.Combinations.Length);
        foreach (var (choice, combinations) in table.Combinations.Index())
        {
            var firstState = table.GetFirstState(choice);
            var lengths = new int[table.GetStateCount(choice)];
            Array.Fill(lengths, StateTable.Impossible);
            foreach (var (result, children) in combinations)
            {
                var isLeaf = children.IsEmpty;
                if (isLeaf ? isExact && previous is not null : previous is null)
                    continue;

                var sum = 1L;
                foreach (var child in children)
                    sum += previous!.ByState[child];

                var length = (int)Math.Min(sum, StateTable.Impossible);
                lengths[result - firstState] = Math.Min(lengths[result - firstState], length);
                byState[result] = Math.Min(byState[result], length);
            }

            byChoice.Add(ImmutableCollectionsMarshal.AsImmutableArray(lengths));
        }

        table.AddNamedLengths(byState);
        return new LengthLevel(ImmutableCollectionsMarshal.AsImmutableArray(byState), byChoice.MoveToImmutable());
    }
}
