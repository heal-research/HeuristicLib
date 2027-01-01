namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>One node of a pattern: a part of the category is this node with children of the given categories.</summary>
internal readonly record struct GrammarStep(int Category, NodePattern Pattern, ImmutableArray<int> Children);

/// <summary>What a category offers to a random choice: one of its steps or another category that it names.</summary>
internal readonly record struct GrammarChoice(int? Step, int? NamedCategory, double Weight);

/// <summary>A grammar whose patterns are split into steps that each add one node.</summary>
/// <remarks>
/// The inner nodes of a pattern get categories of their own, which nobody outside can see. The names of other categories stay
/// separate, because a list of everything that they lead to could be very long.
/// </remarks>
internal sealed class CompiledGrammar
{
    internal const int StartCategory = 0;

    private readonly ImmutableDictionary<string, int> categoryByName;
    private readonly Dictionary<NodeKey, ImmutableArray<int>> stepsByKey;

    /// <param name="steps">The steps.</param>
    /// <param name="choices">The choices of each category in the order of the productions.</param>
    /// <param name="names">Every category with one that it names. All pairs of the named category come first.</param>
    /// <param name="categoryByName">The categories of the nonterminals.</param>
    /// <param name="symbols">The symbols of the patterns.</param>
    internal CompiledGrammar(
        ImmutableArray<GrammarStep> steps, ImmutableArray<ImmutableArray<GrammarChoice>> choices, ImmutableArray<(int Category, int Named)> names,
        ImmutableDictionary<string, int> categoryByName, ValueArray<Symbol> symbols)
    {
        Steps = steps;
        Choices = choices;
        Names = names;
        Symbols = symbols;
        this.categoryByName = categoryByName;
        stepsByKey = steps.Index()
            .GroupBy(entry => entry.Item.Pattern.Key, entry => entry.Index)
            .ToDictionary(group => group.Key, group => group.ToImmutableArray());
    }

    internal ImmutableArray<GrammarStep> Steps { get; }

    internal ImmutableArray<ImmutableArray<GrammarChoice>> Choices { get; }

    internal ImmutableArray<(int Category, int Named)> Names { get; }

    internal int CategoryCount => Choices.Length;

    /// <summary>Gets the symbols in the order of their first use. All variables without a declaration are one symbol.</summary>
    internal ValueArray<Symbol> Symbols { get; }

    internal int FindCategory(Nonterminal nonterminal) => categoryByName[nonterminal.Name];

    /// <summary>Returns the steps that fit to a node if nobody looks at its children.</summary>
    internal ImmutableArray<int> FindSteps(ExpressionNode node)
    {
        // A pattern can say more or less about a parameter, so several keys fit to it.
        return node.Symbol is ParameterSymbol parameter
            ?
            [
                .. FindSteps(NodeKey.Create(parameter, hasBounds: false)),
                .. FindSteps(NodeKey.Create(parameter, hasBounds: true)),
                .. FindSteps(new NodeKey(parameter))
            ]
            : FindSteps(NodeKey.Create(node));
    }

    internal ImmutableArray<int> FindSteps(NodeKey key) => stepsByKey.GetValueOrDefault(key, []);

    /// <summary>Returns whether a pattern accepts a parameter.</summary>
    internal bool Accepts(ParameterSymbol parameter) => !FindSteps(new TerminalNode(parameter)).IsEmpty;

    /// <summary>Finds all categories of every node, from the leaves up.</summary>
    internal CategoryMatches Match(ExpressionNode root)
    {
        var nodes = root.ListPreOrder();
        var matches = new CategoryMatches(nodes.Length, CategoryCount);
        for (var i = nodes.Length - 1; i >= 0; i--)
        {
            foreach (var index in FindSteps(nodes[i]).AsSpan())
            {
                if (HasChildren(Steps[index], i))
                    matches.Add(i, Steps[index].Category);
            }

            foreach (var (category, named) in Names)
            {
                if (matches.Contains(i, named))
                    matches.Add(i, category);
            }
        }

        return matches;

        bool HasChildren(GrammarStep step, int position)
        {
            var child = position + 1;
            foreach (var category in step.Children)
            {
                if (!matches.Contains(child, category))
                    return false;

                child += nodes[child].Length;
            }

            return true;
        }
    }

    /// <summary>Adds the categories that the given ones name, because their parts also belong to these.</summary>
    internal void AddNamedCategories(bool[] categories)
    {
        for (var i = Names.Length - 1; i >= 0; i--)
            categories[Names[i].Named] |= categories[Names[i].Category];
    }

    /// <summary>Uses the declarations of a list of symbols, as building a formula does.</summary>
    /// <param name="symbols">The symbols.</param>
    /// <param name="problems">What does not fit. If it is not empty, there is no result.</param>
    internal CompiledGrammar? Resolve(ValueArray<Symbol> symbols, out IReadOnlyList<string> problems)
    {
        problems = [];

        // The own symbols already are the right ones, also if several of them would match one pattern.
        if (symbols.Equals(Symbols))
            return this;

        var found = new List<string>();
        var steps = ImmutableArray.CreateBuilder<GrammarStep>(Steps.Length);
        foreach (var step in Steps)
        {
            if (step.Pattern.Resolve(symbols, out var problem) is NodePattern pattern)
                steps.Add(step with { Pattern = pattern });
            else
                found.Add(problem!);
        }

        problems = [.. found.Distinct()];
        return problems.Count == 0 ? new CompiledGrammar(steps.MoveToImmutable(), Choices, Names, categoryByName, symbols) : null;
    }
}

/// <summary>The categories of all nodes of a formula. Nodes have their position in the order from the root.</summary>
internal sealed class CategoryMatches(int nodeCount, int categoryCount)
{
    private const int BitsPerWord = 64;

    private readonly int wordsPerNode = (categoryCount + BitsPerWord - 1) / BitsPerWord;
    private readonly ulong[] words = new ulong[(long)nodeCount * ((categoryCount + BitsPerWord - 1) / BitsPerWord)];

    internal bool Contains(int position, int category) => (GetWord(position, category) & GetBit(category)) != 0;

    /// <summary>Counts the nodes without any category, and one more if the whole formula does not belong to the grammar.</summary>
    internal int CountMissing()
    {
        var count = words.Chunk(wordsPerNode).Count(wordsOfNode => Array.TrueForAll(wordsOfNode, word => word == 0));
        return Contains(position: 0, CompiledGrammar.StartCategory) ? count : count + 1;
    }

    internal void Add(int position, int category) => GetWord(position, category) |= GetBit(category);

    private ref ulong GetWord(int position, int category) => ref words[((long)position * wordsPerNode) + (category / BitsPerWord)];

    private static ulong GetBit(int category) => 1UL << (category % BitsPerWord);
}
