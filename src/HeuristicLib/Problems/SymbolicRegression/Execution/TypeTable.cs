using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The types that the formulas of a search space have, and how its symbols combine them.</summary>
/// <remarks>
/// <para>
/// An author only writes what a symbol emits. So the table starts with the terminals and asks <see cref="TypeInference"/>
/// for the result of every symbol with every known type, until no new type appears.
/// </para>
/// <para>
/// Arrays can make the number of types and combinations large, so the table is limited. It prefers types with few
/// operations. A formula may still use others. They are only not found here.
/// </para>
/// </remarks>
internal sealed class TypeTable
{
    internal const int Impossible = int.MaxValue;

    private const int MaximumTypeCount = 256;

    // A long array would have more lengths of segments than there are types, so they are spread evenly.
    private const int MaximumLengthCount = 64;

    // Bounds the time for symbols with data of their own.
    private const int MaximumDrawCount = 1 << 16;
    private const int FreeDrawCount = 4;
    private const int FreeTerminalDrawCount = 64;

    private readonly ValueArray<Symbol> symbols;
    private readonly TypeInference inference;
    private readonly List<ExpressionType> types = [];
    private readonly Dictionary<ExpressionType, int> indices = [];

    // Types that always get a place, also if many others come first. The list has those that no formula has yet.
    private readonly List<ExpressionType> reserved = [new(), new(DType.Int32), new(DType.Boolean)];
    private readonly HashSet<TypeCombination>[] found;
    private readonly bool[] isCut;

    // The table belongs to all copies of a search space, which several threads may use.
    private readonly Lock levelLock = new();
    private readonly LengthLevel noLengths;
    private readonly List<LengthLevel> levels = [];
    private readonly List<LengthLevel> exactLevels = [];

    /// <param name="symbols">The symbols of the search space.</param>
    /// <param name="variableTypes">The types of the readable columns, or <see langword="null"/> if each is one <see cref="double"/> per row.</param>
    /// <param name="requiredType">The type that formulas must have.</param>
    internal TypeTable(ValueArray<Symbol> symbols, IReadOnlyDictionary<string, ExpressionType>? variableTypes, ExpressionType? requiredType)
    {
        this.symbols = symbols;
        inference = new TypeInference(variableTypes);
        found = [.. symbols.Select(_ => new HashSet<TypeCombination>())];
        isCut = new bool[symbols.Count];
        if (requiredType is ExpressionType required && !reserved.Contains(required))
            reserved.AddRange(required.DType == DType.Float64 ? [required, required with { DType = DType.Int32 }] : [required]);
        FindTypes();

        // Equal children follow each other.
        Combinations = [.. found.Select(combinations => combinations.GroupBy(combination => combination.Children).SelectMany(group => group).ToImmutableArray())];
        IsComplete = !isCut.Contains(true) && !symbols.Any(HasOccurrenceData);
        noLengths = LengthLevel.CreateEmpty(this);
        levels.Add(LengthLevel.Create(this, previous: null, isExact: false));
        exactLevels.Add(LengthLevel.Create(this, previous: null, isExact: true));
    }

    /// <summary>Gets the types for which there is a formula.</summary>
    internal IReadOnlyList<ExpressionType> Types => types;

    /// <summary>Gets the combinations for each symbol of the search space. Those with equal children follow each other.</summary>
    internal ImmutableArray<ImmutableArray<TypeCombination>> Combinations { get; }

    /// <summary>Whether the table has everything, so that nothing else is possible.</summary>
    internal bool IsComplete { get; }

    /// <summary>Whether a symbol can have combinations that the table lacks because of its limits.</summary>
    internal bool IsCut(int symbolIndex) => isCut[symbolIndex];

    /// <summary>Returns the position of a type, or <see langword="null"/> if the table lacks it.</summary>
    internal int? FindType(ExpressionType type) => indices.TryGetValue(type, out var index) ? index : null;

    /// <summary>Returns the length of the shortest formula for every type and symbol within a depth.</summary>
    /// <param name="depth">The largest allowed depth, where a single terminal has depth 1. Zero allows nothing.</param>
    /// <param name="isExact">Whether every leaf must have exactly this depth.</param>
    internal LengthLevel GetLengths(int depth, bool isExact)
    {
        lock (levelLock)
        {
            var known = isExact ? exactLevels : levels;
            while (known.Count < depth && !(HasSameLengths(known) && !isExact))
                known.Add(LengthLevel.Create(this, known[^1], isExact));

            return depth <= 0 ? noLengths : known[Math.Min(depth, known.Count) - 1];
        }
    }

    // A larger depth only helps as long as it makes a formula shorter that can be a child.
    private static bool HasSameLengths(List<LengthLevel> known)
    {
        return known.Count > 1 && known[^1].ByType.AsSpan().SequenceEqual(known[^2].ByType.AsSpan());
    }

    private void FindTypes()
    {
        for (var i = 0; i < symbols.Count; i++)
        {
            if (symbols[i].Arity == 0)
                AddTerminal(i);
        }

        var combinedCount = 0;
        AddResults(ref combinedCount);

        // The lengths of segments would fill the table, so everything else comes first.
        var shorterArrays = FindShorterArrays();
        ForEachDrawnSymbol(types.Count, (symbolIndex, inputs) => AddDrawn(symbolIndex, inputs, shorterArrays));
        AddResults(ref combinedCount);
    }

    private void AddTerminal(int symbolIndex)
    {
        if (HasOccurrenceData(symbols[symbolIndex]))
        {
            AddDrawn(symbolIndex, [], [.. reserved]);
            foreach (var result in DrawFreely(symbolIndex, [], FreeTerminalDrawCount))
                Add(symbolIndex, result, []);
            return;
        }

        if (symbols[symbolIndex] is VariableSymbol variable)
        {
            foreach (var result in variable.Variables.Select(inference.FindVariableType).OfType<ExpressionType>())
                Add(symbolIndex, result, []);
        }
        else if (inference.TryInfer(new TerminalNode(symbols[symbolIndex]), [], out var value))
        {
            Add(symbolIndex, value.Type!.Value, []);
        }
    }

    /// <summary>Combines the types until no new one appears.</summary>
    /// <param name="combinedCount">The number of types whose combinations are known already.</param>
    private void AddResults(ref int combinedCount)
    {
        while (combinedCount < types.Count)
        {
            var (firstNew, typeCount) = (combinedCount, types.Count);
            for (var i = 0; i < symbols.Count; i++)
            {
                if (symbols[i].Arity > 0 && !HasOccurrenceData(symbols[i]))
                    AddFunction(i, firstNew, typeCount);
            }

            AddDrawnOccurrences(firstNew, typeCount);
            combinedCount = typeCount;
        }
    }

    /// <summary>Whether an occurrence stores data that only the symbol can draw. The types can depend on them.</summary>
    internal static bool HasOccurrenceData(Symbol symbol)
    {
        return symbol is not (VariableSymbol or ParameterSymbol or ConstantSymbol or FunctionSymbol);
    }

    /// <summary>Whether another value at an occurrence can change its type.</summary>
    internal static bool HasTypedData(Symbol symbol) => symbol is VariableSymbol || HasOccurrenceData(symbol);

    /// <summary>Combines the types before <paramref name="typeCount"/>, of which at least one is new.</summary>
    private void AddFunction(int symbolIndex, int firstNew, int typeCount)
    {
        // The node stands for every occurrence, because none of them has data on which the types depend.
        var node = new TerminalNode(symbols[symbolIndex]);
        var candidates = Enumerable.Range(0, typeCount).ToArray();
        var search = new TypeCombinationSearch(inference, node, types, [.. Enumerable.Repeat(candidates, node.Arity)]);
        var combinations = search.Find(firstNew, [.. found[symbolIndex].Select(entry => (types[entry.Result], entry.Children))], out var isComplete);
        isCut[symbolIndex] |= !isComplete;
        found[symbolIndex].Clear();
        foreach (var (result, children) in combinations)
            Add(symbolIndex, result, children);
    }

    /// <summary>Asks a symbol once for an occurrence that fits to the types and finds the type of its result.</summary>
    internal static bool TryDraw(
        TypeInference inference, Symbol symbol, IRandomNumberGenerator random, ExpressionType[] inputs, ExpressionType? result,
        [NotNullWhen(true)] out ExpressionNode? node, out ExpressionType type)
    {
        type = default;
        if (!symbol.TryCreateNode(random, CreatePlaceholders(symbol.Arity), inputs, result, out node)
            || !inference.TryInfer(node, [.. inputs.Select(input => new InferredValue(input))], out var value))
        {
            return false;
        }

        type = value.Type!.Value;
        return true;
    }

    /// <summary>Asks the symbols with data of their own for occurrences with new types.</summary>
    private void AddDrawnOccurrences(int firstNew, int typeCount)
    {
        ExpressionType[] results = [.. types.Take(typeCount), .. reserved];
        ForEachDrawnSymbol(typeCount, (symbolIndex, inputs) =>
        {
            if (!inputs.Any(input => input >= firstNew))
            {
                AddDrawn(symbolIndex, inputs, results[firstNew..typeCount]);
                return;
            }

            AddDrawn(symbolIndex, inputs, results);

            // Results that differ depend on the drawn value, as the length of a segment does. Each would lead to further ones.
            var free = DrawFreely(symbolIndex, inputs, FreeDrawCount).Distinct().ToArray();
            if (free.Length == 1)
                Add(symbolIndex, free[0], inputs);
        });
    }

    private void ForEachDrawnSymbol(int typeCount, Action<int, ValueArray<int>> add)
    {
        for (var i = 0; i < symbols.Count; i++)
        {
            if (!HasOccurrenceData(symbols[i]))
                continue;

            foreach (var inputs in EnumerateInputs(symbols[i].Arity, GetInputCount(symbols[i].Arity, typeCount)))
                add(i, inputs);
        }
    }

    /// <summary>Asks a symbol once for each wanted result and adds the types that it really gives.</summary>
    private void AddDrawn(int symbolIndex, ValueArray<int> inputs, IReadOnlyList<ExpressionType> results)
    {
        foreach (var type in Draw(symbolIndex, inputs, results.Select(result => (ExpressionType?)result)))
            Add(symbolIndex, type, inputs);
    }

    private IEnumerable<ExpressionType> DrawFreely(int symbolIndex, ValueArray<int> inputs, int count)
    {
        return Draw(symbolIndex, inputs, Enumerable.Repeat<ExpressionType?>(null, count));
    }

    private IEnumerable<ExpressionType> Draw(int symbolIndex, ValueArray<int> inputs, IEnumerable<ExpressionType?> results)
    {
        // A fixed seed, so that equal search spaces have equal tables.
        var random = RandomNumberGenerator.Create(symbolIndex);
        ExpressionType[] inputTypes = [.. inputs.Select(input => types[input])];
        foreach (var result in results)
        {
            if (TryDraw(inference, symbols[symbolIndex], random, inputTypes, result, out _, out var type))
                yield return type;
        }
    }

    /// <summary>Returns the number of types that each child may have, so that there are not too many draws.</summary>
    private static int GetInputCount(int arity, int typeCount)
    {
        var count = typeCount;
        while (Math.Pow(count, arity) * typeCount > MaximumDrawCount)
            count--;

        return count;
    }

    private static IEnumerable<ValueArray<int>> EnumerateInputs(int arity, int typeCount)
    {
        if (arity == 0)
            return [[]];

        return EnumerateInputs(arity - 1, typeCount).SelectMany(_ => Enumerable.Range(0, typeCount), (first, last) => (ValueArray<int>)[.. first, last]);
    }

    /// <summary>Returns the types of arrays that have fewer elements along one dimension, first with the lengths that a function needs.</summary>
    private ExpressionType[] FindShorterArrays()
    {
        // Arrays that only differ along one dimension have the same shorter ones.
        var dimensions = types
            .SelectMany(type => Enumerable.Range(0, type.Shape.Rank).Select(axis => (Shortest: Resize(type, axis, 1), Axis: axis, Length: type.Shape[axis])))
            .GroupBy(entry => (entry.Shortest, entry.Axis), entry => entry.Length)
            .Select(group => (group.Key.Shortest, group.Key.Axis, Length: group.Max()))
            .ToArray();
        var neededLengths = symbols.SelectMany(FindNeededLengths).Distinct().ToArray();
        var count = Math.Clamp((MaximumTypeCount - types.Count) / Math.Max(dimensions.Length, 1), 1, MaximumLengthCount);
        return
        [
            .. dimensions.SelectMany(entry => neededLengths.Where(length => length < entry.Length).Select(length => Resize(entry.Shortest, entry.Axis, length))),
            .. dimensions.SelectMany(entry => Spread(entry.Length, count).Select(length => Resize(entry.Shortest, entry.Axis, length)))
        ];

        static IEnumerable<int> Spread(int length, int count)
        {
            var used = Math.Min(length - 1, count);
            return Enumerable.Range(0, Math.Max(used, 0)).Select(i => 1 + (int)((long)i * (length - 1) / used));
        }

        static ExpressionType Resize(ExpressionType type, int axis, int length)
        {
            int[] lengths = [.. type.Shape];
            lengths[axis] = length;
            return type with { Shape = ArrayShape.Create(lengths) };
        }
    }

    /// <summary>Returns the lengths that the shape rules of a function state as numbers.</summary>
    private static IEnumerable<int> FindNeededLengths(Symbol symbol)
    {
        return symbol switch
        {
            ExternalFunctionSymbol function => function.Versions.Select(version => version.Shape).OfType<ArrayShapeRule>().SelectMany(rule => rule.GetFixedInputLengths()),
            DefinedFunctionSymbol function => function.Body.TraversePreOrder().SelectMany(node => FindNeededLengths(node.Symbol)),
            _ => []
        };
    }

    private void Add(int symbolIndex, ExpressionType result, ValueArray<int> children)
    {
        if (FindType(result) is not int && !TryAddType(result))
            isCut[symbolIndex] = true;
        else
            found[symbolIndex].Add(new TypeCombination(indices[result], children));
    }

    private bool TryAddType(ExpressionType type)
    {
        if (!reserved.Remove(type) && types.Count + reserved.Count >= MaximumTypeCount)
            return false;

        indices.Add(type, types.Count);
        types.Add(type);
        return true;
    }

    /// <summary>Creates children for an occurrence whose real ones do not exist yet.</summary>
    internal static ImmutableArray<ExpressionNode> CreatePlaceholders(int arity)
    {
        return arity < Placeholders.Length ? Placeholders[arity] : [.. Enumerable.Repeat(Placeholder, arity)];
    }

    private static readonly ExpressionNode Placeholder = new TerminalNode(new ArgumentSymbol(0));
    private static readonly ImmutableArray<ImmutableArray<ExpressionNode>> Placeholders =
        [.. Enumerable.Range(0, 4).Select(arity => Enumerable.Repeat(Placeholder, arity).ToImmutableArray())];
}

/// <summary>The lengths of the shortest formulas within one depth. <see cref="TypeTable.Impossible"/> means that there is none.</summary>
/// <param name="ByType">The length for each type.</param>
/// <param name="BySymbol">For each symbol, the length for each type if the symbol stands at the root.</param>
internal sealed record LengthLevel(ImmutableArray<int> ByType, ImmutableArray<ImmutableArray<int>> BySymbol)
{
    internal static LengthLevel CreateEmpty(TypeTable table)
    {
        var none = Enumerable.Repeat(TypeTable.Impossible, table.Types.Count).ToImmutableArray();
        return new LengthLevel(none, [.. table.Combinations.Select(_ => none)]);
    }

    /// <param name="table">The types and their combinations.</param>
    /// <param name="previous">The level for the children, or <see langword="null"/> for a single terminal.</param>
    /// <param name="isExact">Whether every leaf must have exactly the depth of the level.</param>
    internal static LengthLevel Create(TypeTable table, LengthLevel? previous, bool isExact)
    {
        var bySymbol = table.Combinations.Select(combinations =>
        {
            var lengths = new int[table.Types.Count];
            Array.Fill(lengths, TypeTable.Impossible);
            foreach (var (result, children) in combinations)
            {
                var isLeaf = children.IsEmpty;
                if (isLeaf ? isExact && previous is not null : previous is null)
                    continue;

                var length = 1L;
                foreach (var child in children)
                    length += previous!.ByType[child];

                lengths[result] = (int)Math.Min(lengths[result], length);
            }

            return ImmutableCollectionsMarshal.AsImmutableArray(lengths);
        }).ToImmutableArray();

        var byType = Enumerable.Range(0, table.Types.Count)
            .Select(type => bySymbol.Select(lengths => lengths[type]).DefaultIfEmpty(TypeTable.Impossible).Min());
        return new LengthLevel([.. byType], bySymbol);
    }
}
