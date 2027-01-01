namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The states of a grammar: every category with every type that its parts can have.</summary>
/// <remarks>
/// It only looks at types to which the grammar leads, and the data of a symbol come from the patterns. So it needs few of
/// the limits of a <see cref="TypeTable"/>. It looks at 256 types for each category, among which the required result always
/// has a place, and at 4,096 combinations of types for each step.
/// </remarks>
internal sealed class GrammarTable : StateTable
{
    private const int MaximumTypeCount = 256;

    private readonly List<ExpressionType> types = [];
    private readonly int[] firstStates;

    internal GrammarTable(CompiledGrammar grammar, IReadOnlyDictionary<string, ExpressionType>? variableTypes, ExpressionType? requiredType)
    {
        Grammar = grammar;
        var search = new TypeSearch(grammar, new TypeInference(variableTypes), requiredType);
        firstStates = new int[grammar.CategoryCount + 1];
        for (var category = 0; category < grammar.CategoryCount; category++)
        {
            types.AddRange(search.GetTypes(category));
            firstStates[category + 1] = types.Count;
        }

        DistinctTypes = [.. types.Distinct()];
        IsComplete = search.IsComplete;
        Combinations =
        [
            .. grammar.Steps.Select((step, index) => search.GetCombinations(index)
                .Select(entry => FindStates(step, entry))
                .OfType<TypeCombination>()
                .ToImmutableArray())
        ];
        Names =
        [
            .. grammar.Names.SelectMany(pair => Enumerable
                .Range(firstStates[pair.Named], GetStateCountOfCategory(pair.Named))
                .Select(named => (FindState(pair.Category, types[named]), named))
                .Where(states => states.Item1 is not null)
                .Select(states => (states.Item1!.Value, states.named)))
        ];
    }

    internal CompiledGrammar Grammar { get; }

    internal override IReadOnlyList<ExpressionType> Types => types;

    internal override IReadOnlyList<ExpressionType> DistinctTypes { get; }

    /// <summary>Gets the combinations for each step of the grammar.</summary>
    internal override ImmutableArray<ImmutableArray<TypeCombination>> Combinations { get; }

    internal override bool IsComplete { get; }

    internal override ImmutableArray<(int State, int Named)> Names { get; }

    internal override Symbol GetSymbol(int choice) => Grammar.Steps[choice].Pattern.Symbol;

    internal override int GetFirstState(int choice) => firstStates[Grammar.Steps[choice].Category];

    internal override int GetStateCount(int choice) => GetStateCountOfCategory(Grammar.Steps[choice].Category);

    /// <summary>Returns the state of a category with a type, or <see langword="null"/> if it is not known to have such a part.</summary>
    internal int? FindState(int category, ExpressionType type)
    {
        var state = types.IndexOf(type, firstStates[category], GetStateCountOfCategory(category));
        return state < 0 ? null : state;
    }

    /// <summary>Returns the category of a state.</summary>
    internal int GetCategory(int state)
    {
        // Categories without a type have the same first state as the next one.
        var category = Array.BinarySearch(firstStates, state);
        if (category < 0)
            return ~category - 1;

        while (firstStates[category + 1] == state)
            category++;

        return category;
    }

    private int GetStateCountOfCategory(int category) => firstStates[category + 1] - firstStates[category];

    /// <summary>Returns the combination of states, or <see langword="null"/> if the limits have cut one of them.</summary>
    private TypeCombination? FindStates(GrammarStep step, (ExpressionType Result, ImmutableArray<ExpressionType> Children) entry)
    {
        int[] children = [.. entry.Children.Zip(step.Children, (type, category) => FindState(category, type)).OfType<int>()];
        return FindState(step.Category, entry.Result) is int result && children.Length == step.Children.Length
            ? new TypeCombination(result, [.. children])
            : null;
    }

    /// <summary>Finds the types that the parts of each category can have.</summary>
    private sealed class TypeSearch
    {
        private readonly CompiledGrammar grammar;
        private readonly TypeInference inference;

        // The types of all categories, and for each category the positions of its own ones.
        private readonly List<ExpressionType> types;
        private readonly List<int>[] typesByCategory;

        // The first types have a place in every category, also if many others come before them.
        private readonly int reservedCount;
        private readonly (IReadOnlyList<(ExpressionType Result, ValueArray<int> Children)> Found, bool IsComplete)[] combinationsByStep;

        private readonly ILookup<int, int> stepsByChild;
        private readonly ILookup<int, int> usersByNamed;
        private readonly Queue<int> openSteps;
        private readonly bool[] isOpen;
        private bool hasAllTypes = true;

        internal TypeSearch(CompiledGrammar grammar, TypeInference inference, ExpressionType? requiredType)
        {
            this.grammar = grammar;
            this.inference = inference;
            types = [.. TypeTable.FindReservedTypes(requiredType)];
            reservedCount = types.Count;
            typesByCategory = [.. Enumerable.Range(0, grammar.CategoryCount).Select(_ => new List<int>())];
            combinationsByStep = new (IReadOnlyList<(ExpressionType, ValueArray<int>)>, bool)[grammar.Steps.Length];
            stepsByChild = grammar.Steps.Index()
                .SelectMany(entry => entry.Item.Children.Distinct(), (entry, child) => (Child: child, Step: entry.Index))
                .ToLookup(entry => entry.Child, entry => entry.Step);
            usersByNamed = grammar.Names.ToLookup(pair => pair.Named, pair => pair.Category);
            openSteps = new Queue<int>(Enumerable.Range(0, grammar.Steps.Length));
            isOpen = [.. grammar.Steps.Select(_ => true)];
            while (openSteps.TryDequeue(out var step))
            {
                isOpen[step] = false;
                Combine(step);
            }
        }

        internal bool IsComplete => hasAllTypes && Array.TrueForAll(combinationsByStep, combinations => combinations.IsComplete);

        internal IEnumerable<ExpressionType> GetTypes(int category) => typesByCategory[category].Select(type => types[type]);

        internal IEnumerable<(ExpressionType Result, ImmutableArray<ExpressionType> Children)> GetCombinations(int step)
        {
            return combinationsByStep[step].Found.Select(entry => (entry.Result, entry.Children.Select(child => types[child]).ToImmutableArray()));
        }

        /// <summary>Finds the results of a step with the types that its children have so far.</summary>
        private void Combine(int step)
        {
            var (category, pattern, children) = grammar.Steps[step];
            var search = new TypeCombinationSearch(inference, pattern.Sample, types, [.. children.Select(child => typesByCategory[child].ToArray())]);
            var combinations = search.Find(firstNew: 0, known: [], out var isComplete);
            combinationsByStep[step] = (combinations, isComplete);
            AddTypes(category, [.. combinations.Select(entry => FindOrAddType(entry.Result)).Distinct()]);
        }

        private int FindOrAddType(ExpressionType type)
        {
            var known = types.IndexOf(type);
            if (known >= 0)
                return known;

            types.Add(type);
            return types.Count - 1;
        }

        /// <summary>Adds types to a category and to all that name it, and looks again at every step that has one of them as a child.</summary>
        private void AddTypes(int firstCategory, int[] candidates)
        {
            var openCategories = new Stack<int>([firstCategory]);
            while (openCategories.TryPop(out var category))
            {
                var known = typesByCategory[category];
                var previousCount = known.Count;
                var otherCount = known.Count(type => type >= reservedCount);
                foreach (var type in candidates.Except(known).ToArray())
                {
                    if (type >= reservedCount && ++otherCount > MaximumTypeCount - reservedCount)
                        hasAllTypes = false;
                    else
                        known.Add(type);
                }

                if (known.Count == previousCount)
                    continue;

                foreach (var user in usersByNamed[category])
                    openCategories.Push(user);
                foreach (var step in stepsByChild[category].Where(step => !isOpen[step]))
                {
                    isOpen[step] = true;
                    openSteps.Enqueue(step);
                }
            }
        }
    }
}
