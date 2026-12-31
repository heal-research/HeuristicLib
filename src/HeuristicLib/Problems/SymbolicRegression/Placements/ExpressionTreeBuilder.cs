using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Builds a formula or a part of one step by step and offers only what still fits.</summary>
/// <remarks>
/// <para>
/// It starts with one pending <see cref="Position"/>. Each expansion gives a position its symbol and its data and adds
/// pending positions for the children. The order is free. If nothing is pending, <see cref="TryBuild"/> returns the part.
/// </para>
/// <para>
/// A method that starts with <c>Try</c> returns <see langword="false"/> if something does not fit, and then changes nothing.
/// An expansion fits only if types, length and depth allow to complete the part with the symbols of the search space. A later
/// expansion or <see cref="TryBuild"/> can still fail, because nobody knows before which values a symbol with data of its own
/// draws and how much the whole formula has to calculate.
/// </para>
/// <para>
/// Arrays can have very many types. The search looks at 256 types, at up to 64 lengths for each dimension of an array, fewer
/// with many arrays, and at 4,096 combinations of types for each function. Random choices and <see cref="GetAllowedSymbols"/>
/// stay within them. A chosen symbol, value or formula with another type also fits, unless a position that is still pending
/// needs such a type as well.
/// </para>
/// <para>
/// A symbol draws its data, such as the position of an element, for children of certain types. They then need these types.
/// Data that a caller chooses allow every type with which the symbol can calculate.
/// </para>
/// <para>
/// A position of another builder, one that <see cref="TryUndo"/> has removed and one that is not pending are errors, as are
/// other wrong arguments.
/// </para>
/// </remarks>
public sealed class ExpressionTreeBuilder
{
    private const string RemovedMessage = "The position no longer exists, because the expansion above it was undone.";

    // No length limit allows a type that does not fit.
    private const int Forbidden = int.MinValue;

    private readonly ExpressionPlacement placement;
    private readonly ExpressionTreeSearchSpace searchSpace;
    private readonly TypeTable table;
    private readonly TypeInference inference;
    private readonly int maximumDepth;
    private readonly bool isExactDepth;
    private readonly int maximumLength;
    private readonly int? targetLength;

    // The types of the table, followed by others that this part needs.
    private readonly List<ExpressionType> types;

    private readonly List<Position> pending;
    private readonly Stack<Edit> edits = [];
    private readonly Dictionary<string, double> sharedValues = new(StringComparer.Ordinal);

    internal ExpressionTreeBuilder(ExpressionPlacement placement, LeafDepth? leafDepth, int? targetLength)
    {
        this.placement = placement;
        this.targetLength = targetLength;
        searchSpace = placement.SearchSpace;
        table = searchSpace.Types.Table;
        inference = new TypeInference(searchSpace.Types.VariableTypes);
        types = [.. table.Types];
        maximumLength = placement.MaximumLength;
        isExactDepth = leafDepth?.IsExact == true;

        // A part has at least as many nodes as its depth. Without any depth, nothing fits.
        var allowedDepth = Math.Min(placement.MaximumDepth, placement.MaximumLength);
        var depth = leafDepth?.Depth ?? allowedDepth;
        maximumDepth = isExactDepth && depth > allowedDepth ? 0 : Math.Min(depth, allowedDepth);
        Root = new Position(this, parent: null, childIndex: 0, GetLevel(maximumDepth).ByType);
        pending = [Root];
    }

    /// <summary>Gets the position of the whole part.</summary>
    public Position Root { get; }

    /// <summary>Gets the positions without a symbol, from left to right. The list follows every change.</summary>
    public IReadOnlyList<Position> Pending => pending;

    /// <summary>Gets the length of the shortest part that can still result, or <see cref="int.MaxValue"/> if none can.</summary>
    public int ProjectedMinimumLength => Root.MinimumLength;

    /// <summary>Returns the symbols that fit to a pending position, each once and in the order of the search space.</summary>
    /// <param name="position">The position.</param>
    /// <param name="arity">The number of children, or <see langword="null"/> for any number.</param>
    public IReadOnlyList<Symbol> GetAllowedSymbols(Position position, int? arity = null)
    {
        ThrowIfNotPending(position);
        return [.. FindAllowed(position, GetLimits(position)).Select(index => searchSpace.Symbols[index]).Where(symbol => arity is null || symbol.Arity == arity).Distinct()];
    }

    /// <summary>Returns the variables of a symbol that fit to a pending position.</summary>
    public IReadOnlyList<string> GetAllowedVariableNames(Position position, VariableSymbol symbol)
    {
        ThrowIfNotPending(position);
        var limits = GetLimits(position);
        return CanBeVariable(position, symbol) ? [.. symbol.Variables.Distinct(StringComparer.Ordinal).Where(name => IsAllowed(name, limits))] : [];
    }

    /// <summary>Gives a position a symbol without drawing a random number.</summary>
    /// <returns>
    /// Whether the symbol fits. It never does if it needs data that only a value or a random draw can give, such as the name
    /// of a variable or a number with a random start.
    /// </returns>
    public bool TryExpand(Position position, Symbol symbol)
    {
        ThrowIfNotPending(position);
        return TryCreateNode(symbol, random: null, out var node, out var sharedValue) && TryAssign(position, node, maximumSubtreeLength: null, sharedValue);
    }

    /// <summary>Gives a position a symbol with a certain value, such as the name of a variable.</summary>
    /// <exception cref="ArgumentException">The symbol does not allow the value.</exception>
    public bool TryExpand<T>(Position position, Symbol<T> symbol, T value)
        where T : IEquatable<T>
    {
        ThrowIfNotPending(position);
        return TryAssign(position, symbol.CreateNode(value, TypeTable.CreatePlaceholders(symbol.Arity)), maximumSubtreeLength: null);
    }

    /// <summary>Gives a position a random symbol with random data, by the weights of the search space.</summary>
    /// <param name="position">The position.</param>
    /// <param name="random">Draws the symbol and its data.</param>
    /// <param name="preference">Which of the possible symbols to prefer.</param>
    /// <param name="maximumSubtreeLength">A tighter limit for the length of the part below the position, including it.</param>
    /// <param name="allowedSymbols">The symbols to choose from, or <see langword="null"/> for all.</param>
    /// <returns>Whether a symbol fits.</returns>
    public bool TryExpand(
        Position position, IRandomNumberGenerator random, ExpansionPreference preference = ExpansionPreference.Any,
        int? maximumSubtreeLength = null, IReadOnlyList<Symbol>? allowedSymbols = null)
    {
        ThrowIfNotPending(position);
        if (maximumSubtreeLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumSubtreeLength), maximumSubtreeLength, "The largest length must be positive.");

        var limits = GetLimits(position, maximumSubtreeLength);
        var candidates = FindAllowed(position, limits);
        if (allowedSymbols is not null)
            candidates.RemoveAll(index => !allowedSymbols.Contains(searchSpace.Symbols[index]));

        while (candidates.Count > 0)
        {
            var (preferred, preferredLimits) = SelectPreferred(position, candidates, limits, preference);
            var weights = searchSpace.SelectionWeights;
            var sampler = new WeightedIndexSampler(preferred.Count, weights.IsEmpty ? null : [.. preferred.Select(index => weights[index])]);
            var selected = preferred[sampler.Sample(random)];
            if (TryAssignRandomly(position, selected, random, preferredLimits, maximumSubtreeLength))
                return true;

            // Only a symbol with data of its own can fail here.
            candidates.Remove(selected);
        }

        return false;
    }

    /// <summary>Gives a position a random variable, by the weights of the symbol.</summary>
    /// <param name="position">The position.</param>
    /// <param name="symbol">The group of variables.</param>
    /// <param name="random">Draws the variable.</param>
    /// <param name="allowedNames">The names to choose from.</param>
    /// <returns>Whether one of the names fits.</returns>
    public bool TryExpand(Position position, VariableSymbol symbol, IRandomNumberGenerator random, IReadOnlyList<string> allowedNames)
    {
        ThrowIfNotPending(position);
        var limits = GetLimits(position);
        return CanBeVariable(position, symbol)
            && symbol.TryDraw(random, name => allowedNames.Contains(name, StringComparer.Ordinal) && IsAllowed(name, limits), out var name)
            && TryAssign(position, symbol.CreateNode(name), maximumSubtreeLength: null);
    }

    /// <summary>Puts a finished formula at a position. It is one step for <see cref="TryUndo"/>.</summary>
    /// <remarks>If the part has no value yet for one of its named parameters, it takes that of the formula.</remarks>
    public bool TryAttach(Position position, ExpressionTree tree)
    {
        ThrowIfNotPending(position);
        var remainingDepth = GetRemainingDepth(position);
        var hasDepth = isExactDepth ? HasLeavesAt(tree.Root, remainingDepth) : tree.Depth <= remainingDepth;
        if (!hasDepth || !searchSpace.ContainsNodes(tree.Root) || !inference.TryInfer(tree.Root, out var value))
            return false;

        var typeCount = types.Count;
        var type = FindOrAddType(value.Type!.Value);
        if (!TryFit(position, new Dictionary<int, int> { [type] = tree.Length }, GetLimits(position), out var added))
        {
            RemoveTypes(typeCount);
            return false;
        }

        var lengths = CreateLengths();
        lengths[type] = tree.Length;
        var newParameters = tree.SharedParameters.Items.Where(parameter => !sharedValues.ContainsKey(parameter.Name!)).ToArray();
        foreach (var parameter in newParameters)
            sharedValues.Add(parameter.Name!, parameter.Value);

        var state = new PositionState([], IsComplete: type < table.Types.Count, ImmutableCollectionsMarshal.AsImmutableArray(lengths));
        Commit(position, tree.Root, [], state, maximumSubtreeLength: null, childTypes: null, added, [.. newParameters.Select(parameter => parameter.Name!)], typeCount);
        position.Attach(tree.Root);
        return true;
    }

    /// <summary>Takes back the last expansion, including its effect on other positions.</summary>
    /// <returns>Whether there was one.</returns>
    public bool TryUndo()
    {
        if (!edits.TryPop(out var edit))
            return false;

        var position = edit.Position;
        pending.RemoveRange(edit.PendingIndex, position.IsAttached ? 0 : position.Children.Length);
        pending.Insert(edit.PendingIndex, position);
        foreach (var name in edit.NewNames)
            sharedValues.Remove(name);

        foreach (var (changed, state) in edit.Previous)
            changed.State = state;

        RemoveTypes(edit.TypeCount);
        position.Clear();
        return true;
    }

    /// <summary>Returns the finished part.</summary>
    /// <returns>Whether nothing is pending and <see cref="ExpressionPlacement"/> allows the part.</returns>
    public bool TryBuild([NotNullWhen(true)] out ExpressionTree? subtree)
    {
        subtree = null;
        if (pending.Count > 0)
            return false;

        var root = Build(Root);
        var built = new ExpressionTree(root, SharedParameters.Create(root, declaration => sharedValues[declaration.ParameterName!]));
        if (!placement.Allows(built))
            return false;

        subtree = built;
        return true;
    }

    private static ExpressionNode Build(Position position)
    {
        if (position.IsAttached || position.Children.IsEmpty)
            return position.Node!;

        return position.Node!.WithChildren([.. position.Children.Select(Build)]);
    }

    private bool TryAssignRandomly(Position position, int symbolIndex, IRandomNumberGenerator random, int[] limits, int? maximumSubtreeLength)
    {
        var symbol = searchSpace.Symbols[symbolIndex];
        if (TypeTable.HasOccurrenceData(symbol))
            return TryAssignWithData(position, symbolIndex, random, limits, maximumSubtreeLength);
        if (symbol is VariableSymbol variable)
        {
            return variable.TryDraw(random, name => IsAllowed(name, limits), out var name)
                && TryAssign(position, variable.CreateNode(name), maximumSubtreeLength);
        }

        return TryCreateNode(symbol, random, out var node, out var sharedValue) && TryAssign(position, node, maximumSubtreeLength, sharedValue);
    }

    /// <summary>Lets a symbol draw data until they fit.</summary>
    /// <remarks>
    /// The data can depend on the types of the children, which do not exist yet. So this first chooses these types, with the
    /// chances that random children have, and the position keeps them.
    /// </remarks>
    private bool TryAssignWithData(Position position, int symbolIndex, IRandomNumberGenerator random, int[] limits, int? maximumSubtreeLength)
    {
        var childDepth = GetRemainingDepth(position) - 1;
        var childLengths = GetLevel(childDepth).ByType;
        var inputs = new List<(ValueArray<int> Types, List<ExpressionType> Results, int LongestLimit)>();
        foreach (var combination in table.Combinations[symbolIndex])
        {
            var length = GetLength(combination, childLengths);
            if (!IsWithin(length, limits[combination.Result]))
                continue;

            if (inputs.Count == 0 || inputs[^1].Types != combination.Children)
                inputs.Add((combination.Children, [], 0));
            inputs[^1].Results.Add(types[combination.Result]);
            inputs[^1] = inputs[^1] with { LongestLimit = Math.Max(inputs[^1].LongestLimit, limits[combination.Result]) };
        }

        if (inputs.Count == 0)
            return false;

        // Children that can only have the length 1 must be terminals.
        var chances = inputs.ConvertAll(entry => searchSpace.TypeFrequencies.GetChance(
            entry.LongestLimit <= 1 + entry.Types.Count ? Math.Min(childDepth, 1) : childDepth, entry.Types));
        var (childTypes, results, _) = inputs[new WeightedIndexSampler(chances).Sample(random)];
        ExpressionType[] inputTypes = [.. childTypes.Select(child => types[child])];
        return ExpressionPlacement.TryDraw(random, [.. results], result =>
            TypeTable.TryDraw(inference, searchSpace.Symbols[symbolIndex], random, inputTypes, result, out var node, out var type)
            && !(table.FindType(type) is int index && limits[index] == Forbidden)
            && TryAssign(position, node, maximumSubtreeLength, childTypes: childTypes));
    }

    /// <summary>Gives a position a node with its data, if the part can still be completed.</summary>
    /// <param name="position">The pending position.</param>
    /// <param name="node">The node, whose children are placeholders.</param>
    /// <param name="maximumSubtreeLength">A tighter limit for the part below the position.</param>
    /// <param name="sharedValue">The value of a named parameter.</param>
    /// <param name="childTypes">The types that the children must have, or <see langword="null"/> for all with which the node can calculate.</param>
    private bool TryAssign(
        Position position, ExpressionNode node, int? maximumSubtreeLength, double? sharedValue = null, ValueArray<int>? childTypes = null)
    {
        var remainingDepth = GetRemainingDepth(position);
        var isLeafAllowed = remainingDepth == 1 || (remainingDepth > 1 && !isExactDepth);
        if ((node.Arity == 0 ? !isLeafAllowed : remainingDepth <= 1) || !searchSpace.ContainsNode(node))
            return false;

        var typeCount = types.Count;
        var childLengths = GetLevel(remainingDepth - 1).ByType;
        var limits = GetLimits(position, maximumSubtreeLength);
        var combinations = FindCombinations(node, childTypes, childLengths, limits, out var isComplete);
        var shortest = new Dictionary<int, int>();
        foreach (var combination in combinations)
        {
            var length = GetLength(combination, childLengths);
            if (length <= (maximumSubtreeLength ?? maximumLength) && length < shortest.GetValueOrDefault(combination.Result, TypeTable.Impossible))
                shortest[combination.Result] = length;
        }

        if (!TryFit(position, shortest, limits, out var added))
        {
            RemoveTypes(typeCount);
            return false;
        }

        ImmutableArray<Position> children = [.. Enumerable.Range(0, node.Arity).Select(i => new Position(this, position, i, childLengths))];
        ImmutableArray<string> newNames = [];
        if (node.Symbol is ParameterSymbol { ParameterName: string name } && sharedValue is double value && sharedValues.TryAdd(name, value))
            newNames = [name];

        var state = new PositionState(combinations, isComplete, CalculateLengths(combinations, children, maximumSubtreeLength));
        Commit(position, node, children, state, maximumSubtreeLength, childTypes, added, newNames, typeCount);
        return true;
    }

    /// <summary>Creates a node without the help of a value. Without a random number generator, all data must be fixed.</summary>
    private bool TryCreateNode(
        Symbol symbol, IRandomNumberGenerator? random, [NotNullWhen(true)] out ExpressionNode? node, out double? sharedValue)
    {
        node = null;
        sharedValue = null;
        switch (symbol)
        {
            case ParameterSymbol { ParameterName: string name } shared:
                if (sharedValues.TryGetValue(name, out var known))
                    sharedValue = known;
                else if (placement.Destination?.Tree.SharedParameters.TryGet(name, out var parameter) == true && parameter.Declaration.Equals(shared))
                    sharedValue = parameter.Value;
                else if (random is not null || shared.HasFixedStart)
                    sharedValue = shared.CreateInitialNumber(random);
                else
                    return false;

                node = new TerminalNode(shared);
                return true;
            case ParameterSymbol parameterSymbol when random is not null || parameterSymbol.HasFixedStart:
                node = parameterSymbol.CreateOccurrence(parameterSymbol.CreateInitialNumber(random));
                return true;
            case ConstantSymbol:
                node = new TerminalNode(symbol);
                return true;
            case FunctionSymbol function when random is not null || function.LocalParameters.All(parameter => parameter.HasFixedStart):
                node = function.CreateNode(TypeTable.CreatePlaceholders(function.Arity), function.CreateLocalValues(random));
                return true;
            default:
                return false;
        }
    }

    /// <summary>Finds the types with which a node can calculate.</summary>
    /// <param name="node">The node.</param>
    /// <param name="childTypes">The types of the children, or <see langword="null"/> for all possible ones.</param>
    /// <param name="childLengths">The lengths of the children, by their type.</param>
    /// <param name="limits">The limits for the results.</param>
    /// <param name="isComplete">Whether there are no others.</param>
    private ImmutableArray<TypeCombination> FindCombinations(
        ExpressionNode node, ValueArray<int>? childTypes, ImmutableArray<int> childLengths, int[] limits, out bool isComplete)
    {
        if (node.Arity > 0 && !TypeTable.HasOccurrenceData(node.Symbol))
        {
            var symbolIndex = searchSpace.Symbols.AsSpan().IndexOf(node.Symbol);
            var known = table.Combinations[symbolIndex];
            isComplete = !table.IsCut(symbolIndex);
            if (isComplete || known.Any(combination => IsWithin(GetLength(combination, childLengths), limits[combination.Result])))
                return known;
        }

        // The table cannot know all data or, here, all types.
        int[] possible = [.. Enumerable.Range(0, childLengths.Length).Where(type => childLengths[type] != TypeTable.Impossible)];
        int[][] candidates = [.. Enumerable.Range(0, node.Arity).Select(child => childTypes is ValueArray<int> given ? [given[child]] : possible)];
        var found = new TypeCombinationSearch(inference, node, types, candidates).Find(firstNew: 0, known: [], out isComplete)
            .Select(entry => new TypeCombination(FindOrAddType(entry.Result), entry.Children))
            .ToImmutableArray();
        isComplete &= found.All(combination => combination.Result < table.Types.Count);
        return found;
    }

    private int FindOrAddType(ExpressionType type)
    {
        if (table.FindType(type) is int known)
            return known;

        var index = types.IndexOf(type, table.Types.Count);
        if (index >= 0)
            return index;

        types.Add(type);
        return types.Count - 1;
    }

    private void RemoveTypes(int count) => types.RemoveRange(count, types.Count - count);

    /// <summary>Records an expansion and updates the ancestors.</summary>
    private void Commit(
        Position position, ExpressionNode node, ImmutableArray<Position> children, PositionState state, int? maximumSubtreeLength,
        ValueArray<int>? childTypes, IReadOnlyList<ImmutableArray<TypeCombination>> added, ImmutableArray<string> newNames, int previousTypeCount)
    {
        var previous = ImmutableArray.CreateBuilder<(Position, PositionState)>(position.Depth + 1);
        for (var current = position; current is not null; current = current.Parent)
            previous.Add((current, current.State));

        var pendingIndex = pending.IndexOf(position);
        edits.Push(new Edit(position, pendingIndex, previous.MoveToImmutable(), newNames, previousTypeCount));
        pending.RemoveAt(pendingIndex);
        pending.InsertRange(pendingIndex, children);

        position.Node = node;
        position.Children = children;
        position.MaximumSubtreeLength = maximumSubtreeLength;
        position.ChildTypes = childTypes;
        position.State = state;
        for (var ancestor = position.Parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            var (combinations, isComplete, _) = ancestor.State;
            var level = position.Depth - ancestor.Depth - 1;
            if (level < added.Count)
                (combinations, isComplete) = ([.. combinations.Union(added[level])], false);

            ancestor.State = new PositionState(
                combinations, isComplete, CalculateLengths(combinations, ancestor.Children, ancestor.MaximumSubtreeLength));
        }
    }

    /// <summary>Calculates the length of the shortest part for each type that it can have.</summary>
    private ImmutableArray<int> CalculateLengths(ImmutableArray<TypeCombination> combinations, ImmutableArray<Position> children, int? maximumSubtreeLength)
    {
        var lengths = CreateLengths();
        foreach (var combination in combinations)
        {
            var length = 1 + GetOtherLength(children, combination.Children, excludedChild: -1);
            if (length <= (maximumSubtreeLength ?? int.MaxValue))
                lengths[combination.Result] = (int)Math.Min(lengths[combination.Result], length);
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(lengths);
    }

    private int[] CreateLengths()
    {
        var lengths = new int[types.Count];
        Array.Fill(lengths, TypeTable.Impossible);
        return lengths;
    }

    /// <summary>Adds up the shortest lengths of all children except one. The sum is too large for any limit if one is impossible.</summary>
    private static long GetOtherLength(ImmutableArray<Position> children, ValueArray<int> childTypes, int excludedChild)
    {
        var length = 0L;
        for (var i = 0; i < children.Length; i++)
        {
            if (i != excludedChild)
                length += children[i].GetLength(childTypes[i]);
        }

        return length;
    }

    /// <summary>Returns the length of a symbol with the shortest children.</summary>
    private static int GetLength(TypeCombination combination, ImmutableArray<int> childLengths)
    {
        var length = 1L;
        foreach (var child in combination.Children)
            length += childLengths[child];

        return (int)Math.Min(length, TypeTable.Impossible);
    }

    private static bool IsWithin(int length, int limit) => length != TypeTable.Impossible && length <= limit;

    /// <summary>
    /// Finds the largest length that a position may have for each type, so that the rest can still be completed. The types
    /// restrict each other only between a parent and its children, so one way from the root is enough.
    /// </summary>
    private int[] GetLimits(Position position, int? maximumSubtreeLength = null) => GetLimits(position, maximumLength, hasSubtreeLimits: true, maximumSubtreeLength);

    /// <param name="position">The position.</param>
    /// <param name="rootLength">The largest length of the whole part.</param>
    /// <param name="hasSubtreeLimits">Whether the tighter limits of single expansions apply.</param>
    /// <param name="maximumSubtreeLength">A further limit for the position itself.</param>
    private int[] GetLimits(Position position, int rootLength, bool hasSubtreeLimits, int? maximumSubtreeLength)
    {
        var limits = new int[types.Count];
        Array.Fill(limits, Forbidden);
        if (position.Parent is not Position parent)
        {
            for (var type = 0; type < limits.Length; type++)
            {
                if (placement.Accepts(types[type]))
                    limits[type] = rootLength;
            }
        }
        else
        {
            var parentLimits = GetLimits(parent, rootLength, hasSubtreeLimits, hasSubtreeLimits ? parent.MaximumSubtreeLength : null);
            foreach (var combination in parent.State.Combinations)
            {
                ref var limit = ref limits[combination.Children[position.ChildIndexValue]];
                limit = Math.Max(limit, GetChildLimit(parent, combination, position.ChildIndexValue, parentLimits[combination.Result]));
            }
        }

        if (maximumSubtreeLength is int subtreeLimit)
        {
            for (var type = 0; type < limits.Length; type++)
                limits[type] = Math.Min(limits[type], subtreeLimit);
        }

        return limits;
    }

    /// <summary>Returns the length that remains for one child if its siblings are as short as possible.</summary>
    private static int GetChildLimit(Position parent, TypeCombination combination, int child, int parentLimit)
    {
        var otherLength = GetOtherLength(parent.Children, combination.Children, child);
        return parentLimit == Forbidden || otherLength >= TypeTable.Impossible ? Forbidden : (int)(parentLimit - 1 - otherLength);
    }

    /// <summary>Returns whether the rest can still be completed if a position has one of the given types.</summary>
    /// <param name="position">The position.</param>
    /// <param name="lengths">The length of the shortest part for each type.</param>
    /// <param name="limits">The limits for the types that the position can have as far as the search knows.</param>
    /// <param name="added">Combinations that the ancestors need for it and did not know, from the parent upwards. It is usually empty.</param>
    private bool TryFit(Position position, Dictionary<int, int> lengths, int[] limits, out IReadOnlyList<ImmutableArray<TypeCombination>> added)
    {
        added = [];
        if (lengths.Any(entry => entry.Key < limits.Length && entry.Value <= limits[entry.Key]))
            return true;

        // Usually the ancestors know all combinations, so there is nothing to find.
        var isComplete = lengths.Keys.All(type => type < table.Types.Count);
        for (var ancestor = position.Parent; ancestor is not null; ancestor = ancestor.Parent)
            isComplete &= ancestor.State.IsComplete;

        return !isComplete && TryFindCombinations(position, lengths, out added);
    }

    /// <summary>Asks one ancestor after the other whether it can calculate with the types.</summary>
    private bool TryFindCombinations(Position position, Dictionary<int, int> lengths, out IReadOnlyList<ImmutableArray<TypeCombination>> added)
    {
        var found = new List<ImmutableArray<TypeCombination>>();
        added = found;
        for (var child = position; child.Parent is Position parent; child = parent)
        {
            int[][] candidates = [.. parent.Children.Select(sibling => sibling == child ? [.. lengths.Keys] : sibling.GetPossibleTypes())];
            if (parent.ChildTypes is ValueArray<int> drawnFor)
                candidates = [.. candidates.Zip(drawnFor, (possible, type) => Array.FindAll(possible, candidate => candidate == type))];

            var combinations = ImmutableArray.CreateBuilder<TypeCombination>();
            var parentLengths = new Dictionary<int, int>();
            foreach (var (type, childTypes) in new TypeCombinationSearch(inference, parent.Node!, types, candidates).Find(firstNew: 0, known: [], out _))
            {
                var length = 1 + lengths[childTypes[child.ChildIndexValue]] + GetOtherLength(parent.Children, childTypes, child.ChildIndexValue);
                if (length > (parent.MaximumSubtreeLength ?? maximumLength))
                    continue;

                var index = FindOrAddType(type);
                combinations.Add(new TypeCombination(index, childTypes));
                parentLengths[index] = (int)Math.Min(length, parentLengths.GetValueOrDefault(index, TypeTable.Impossible));
            }

            found.Add(combinations.ToImmutable());
            lengths = parentLengths;
        }

        return lengths.Any(entry => entry.Value <= maximumLength && placement.Accepts(types[entry.Key]));
    }

    private int GetRemainingDepth(Position position) => maximumDepth - position.Depth;

    private LengthLevel GetLevel(int depth) => table.GetLengths(depth, isExactDepth);

    /// <summary>Returns the positions of the symbols with which the part can still be completed.</summary>
    private List<int> FindAllowed(Position position, int[] limits)
    {
        var bySymbol = GetLevel(GetRemainingDepth(position)).BySymbol;
        return [.. Enumerable.Range(0, bySymbol.Length).Where(symbol => HasFittingType(bySymbol[symbol], limits))];
    }

    private static bool HasFittingType(ImmutableArray<int> lengths, int[] limits) => FindShortest(lengths, offsets: limits, limits) is not null;

    /// <summary>Returns the smallest difference between a length and its offset among the types within the limits, if there is one.</summary>
    private static int? FindShortest(ImmutableArray<int> lengths, int[] offsets, int[] limits)
    {
        int? shortest = null;
        for (var type = 0; type < lengths.Length; type++)
        {
            if (IsWithin(lengths[type], limits[type]))
                shortest = Math.Min(shortest ?? int.MaxValue, lengths[type] - offsets[type]);
        }

        return shortest;
    }

    /// <summary>Keeps the preferred symbols, and tightens the limits if the whole part should have a certain length.</summary>
    /// <returns>At least one symbol, because a preference that nothing meets does not count.</returns>
    private (List<int> Symbols, int[] Limits) SelectPreferred(Position position, List<int> candidates, int[] limits, ExpansionPreference preference)
    {
        var operations = candidates.FindAll(symbol => searchSpace.Symbols[symbol].Arity > 0);
        var preferred = preference == ExpansionPreference.Operation && operations.Count > 0 ? operations : candidates;
        if (targetLength is null && preference != ExpansionPreference.Shortest)
            return (preferred, limits);

        // With the length 0 for the whole part, the negative limit is the length of everything else.
        var bySymbol = GetLevel(GetRemainingDepth(position)).BySymbol;
        var others = GetLimits(position, rootLength: 0, hasSubtreeLimits: false, maximumSubtreeLength: null);
        var wantedLength = preference == ExpansionPreference.Shortest
            ? preferred.Min(symbol => FindShortest(bySymbol[symbol], others, limits)!.Value)
            : targetLength!.Value;
        int[] tighter = [.. limits.Zip(others, (limit, other) => limit == Forbidden ? Forbidden : Math.Min(limit, wantedLength + other))];
        var fitting = preferred.FindAll(symbol => HasFittingType(bySymbol[symbol], tighter));
        return fitting.Count > 0 ? (fitting, tighter) : (preferred, limits);
    }

    /// <summary>Returns whether a position may be a leaf, and one with this symbol.</summary>
    private bool CanBeVariable(Position position, VariableSymbol symbol)
    {
        var remainingDepth = GetRemainingDepth(position);
        return remainingDepth >= 1 && (!isExactDepth || remainingDepth == 1) && searchSpace.ContainsNode(symbol.CreateNode(symbol.Variables[0]));
    }

    private bool IsAllowed(string variableName, int[] limits)
    {
        return inference.FindVariableType(variableName) is ExpressionType type && table.FindType(type) is int index && limits[index] >= 1;
    }

    private static bool HasLeavesAt(ExpressionNode node, int depth)
    {
        return node.Arity == 0
            ? depth == 1
            : depth > 1 && Enumerable.Range(0, node.Arity).All(i => HasLeavesAt(node.GetChild(i), depth - 1));
    }

    private void ThrowIfNotPending(Position position)
    {
        if (!position.BelongsTo(this))
            throw new ArgumentException("The position belongs to another builder.", nameof(position));
        if (position.IsRemoved)
            throw new ArgumentException(RemovedMessage, nameof(position));
        if (!position.IsPending)
            throw new ArgumentException("The position already has a symbol. Undo its expansion before choosing another one.", nameof(position));
    }

    /// <param name="Position">The expanded position.</param>
    /// <param name="PendingIndex">Its place among the pending positions.</param>
    /// <param name="Previous">The state of the position and its ancestors before the expansion.</param>
    /// <param name="NewNames">The named parameters that got their value.</param>
    /// <param name="TypeCount">The number of types before the expansion.</param>
    private readonly record struct Edit(
        Position Position, int PendingIndex, ImmutableArray<(Position Position, PositionState State)> Previous, ImmutableArray<string> NewNames,
        int TypeCount);

    /// <summary>What is known about the types of a position.</summary>
    /// <param name="Combinations">The types with which an expanded position can calculate.</param>
    /// <param name="IsComplete">Whether there are no other combinations, and all their types are in the table.</param>
    /// <param name="Lengths">For each type the length of the shortest part. Types that were added later are missing at the end.</param>
    internal readonly record struct PositionState(ImmutableArray<TypeCombination> Combinations, bool IsComplete, ImmutableArray<int> Lengths);

    /// <summary>One place in the part. It is pending until an expansion gives it a symbol.</summary>
    public sealed class Position
    {
        private readonly ExpressionTreeBuilder builder;

        internal Position(ExpressionTreeBuilder builder, Position? parent, int childIndex, ImmutableArray<int> lengths)
        {
            this.builder = builder;
            Parent = parent;
            ChildIndexValue = childIndex;
            Depth = parent is null ? 0 : parent.Depth + 1;
            State = new PositionState([], IsComplete: true, lengths);
        }

        public Position? Parent { get; }

        /// <summary>Gets the position among the children of <see cref="Parent"/>, or <see langword="null"/> for the root.</summary>
        public int? ChildIndex => IsRoot ? null : ChildIndexValue;

        /// <summary>Gets the number of positions above this one, which is 0 for the root as in <see cref="ExpressionPoint"/>.</summary>
        public int Depth { get; }

        public bool IsRoot => Parent is null;

        public bool IsPending => Existing.Node is null;

        /// <summary>Gets the symbol, or <see langword="null"/> if the position is pending.</summary>
        public Symbol? Symbol => Existing.Node?.Symbol;

        /// <summary>
        /// Gets the smallest length that the part below this position can still have, including the position itself. It is
        /// <see cref="int.MaxValue"/> if nothing fits.
        /// </summary>
        public int MinimumLength => GetLengthRange().Minimum;

        /// <summary>
        /// Gets the largest length that the part below this position may have if all other positions stay as short as possible.
        /// It is 0 if nothing fits.
        /// </summary>
        public int MaximumLength => GetLengthRange().Maximum;

        internal int ChildIndexValue { get; }

        // The children of the node are placeholders, unless the position is attached.
        internal ExpressionNode? Node { get; set; }

        internal ImmutableArray<Position> Children { get; set; } = [];

        internal PositionState State { get; set; }

        internal int? MaximumSubtreeLength { get; set; }

        /// <summary>The types of the children for which the symbol has drawn its data, or <see langword="null"/> if others fit as well.</summary>
        internal ValueArray<int>? ChildTypes { get; set; }

        internal bool IsAttached { get; private set; }

        internal bool IsRemoved { get; private set; }

        // Nobody can tell what a removed position shows, so it shows nothing.
        private Position Existing => IsRemoved ? throw new InvalidOperationException(RemovedMessage) : this;

        /// <summary>Returns a child. A pending position has none.</summary>
        public Position Child(int index)
        {
            var children = Existing.Children;
            if (index < 0 || index >= children.Length)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"The position has {children.Length} children.");

            return children[index];
        }

        public IEnumerable<Position> TraverseChildren() => Existing.Children;

        /// <summary>Lists this position and all below it, each before its children. Pending ones are included.</summary>
        public IEnumerable<Position> TraversePreOrder() => Existing.Children.SelectMany(child => child.TraversePreOrder()).Prepend(this);

        /// <summary>Reads the data of the symbol, such as the name of a variable, if the position has data of this type.</summary>
        public bool TryGetValue<T>([MaybeNullWhen(false)] out T value)
            where T : IEquatable<T>
        {
            var node = Existing.Node as ExpressionNode<T>;
            value = node is null ? default : node.Value;
            return node is not null;
        }

        internal bool BelongsTo(ExpressionTreeBuilder other) => ReferenceEquals(builder, other);

        internal int GetLength(int type) => type < State.Lengths.Length ? State.Lengths[type] : TypeTable.Impossible;

        internal int[] GetPossibleTypes() => [.. Enumerable.Range(0, State.Lengths.Length).Where(type => State.Lengths[type] != TypeTable.Impossible)];

        /// <summary>Shows the nodes of a finished formula as positions.</summary>
        internal void Attach(ExpressionNode node)
        {
            Node = node;
            IsAttached = true;
            Children = [.. Enumerable.Range(0, node.Arity).Select(i => new Position(builder, this, i, []))];
            foreach (var child in Children)
                child.Attach(node.GetChild(child.ChildIndexValue));
        }

        internal void Clear()
        {
            foreach (var removed in Children.SelectMany(child => child.TraversePreOrder()).ToArray())
                removed.IsRemoved = true;

            Node = null;
            Children = [];
            MaximumSubtreeLength = null;
            ChildTypes = null;
            IsAttached = false;
        }

        private (int Minimum, int Maximum) GetLengthRange()
        {
            if (Existing.IsAttached)
                return (Node!.Length, Node.Length);

            var limits = builder.GetLimits(this, MaximumSubtreeLength);
            var possible = GetPossibleTypes().Where(type => IsWithin(State.Lengths[type], limits[type])).ToArray();
            return possible.Length == 0 ? (int.MaxValue, 0) : (possible.Min(type => State.Lengths[type]), possible.Max(type => limits[type]));
        }
    }
}
